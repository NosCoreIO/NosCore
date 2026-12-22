//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Autofac;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Database.Entities;
using NosCore.Database.Hosting;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace NosCore.Database.Tests
{
    [TestClass]
    public class PersistenceModuleTests
    {
        private IContainer Container;
        private WeakReference Context;

        [TestCleanup]
        public void Cleanup() => Container.Dispose();

        [TestMethod]
        public void AContextADaoDisposedIsNotKeptByTheContainer()
        {
            new Spec("A context a DAO disposed is not kept by the container")
                .Given(TheContainerOfAServer)
                .When(AContextIsCreatedAndDisposed)
                .Then(TheContextCanBeCollected)
                .Execute();
        }

        [TestMethod]
        public void AStaticListKeepsItsTextWithoutTheContainerHoldingTheTranslations()
        {
            new Spec("A static list keeps its text without the container holding the translation tables")
                .Given(TheContainerOfAServerLoadingTheItems)
                .Then(TheItemsHaveTheirName)
                .And(TheContainerHoldsNoTranslationTable)
                .Execute();
        }

        private void TheContainerOfAServerLoadingTheItems()
        {
            var options = new DbContextOptionsBuilder<NosCoreContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            using (var context = new NosCoreContext(options))
            {
                context.Set<I18NItem>().Add(new I18NItem { Key = "item_key", RegionType = RegionType.EN, Text = "Wooden Stick" });
                context.Set<Item>().Add(new Item { VNum = 1, Name = "item_key" });
                context.SaveChanges();
            }

            var builder = new ContainerBuilder();
            builder.RegisterInstance(options).As<DbContextOptions>();
            builder.RegisterGeneric(typeof(NullLogger<>)).As(typeof(ILogger<>));
            builder.RegisterInstance(new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);
            builder.RegisterModule(new PersistenceModule { LoadsStaticList = static type => type == typeof(ItemDto) });
            builder.RegisterInstance(new Mock<ILogLanguageLocalizer<NosCore.Dao.Resource.LogLanguageKey>>().Object);
            Container = builder.Build();
        }

        private void TheItemsHaveTheirName() =>
            Assert.AreEqual("Wooden Stick", Container.Resolve<List<ItemDto>>().Single().Name[RegionType.EN]);

        private void TheContainerHoldsNoTranslationTable() =>
            Assert.IsFalse(Container.IsRegistered<IDictionary<Type, Dictionary<string, Dictionary<RegionType, II18NDto>>>>());

        private void TheContainerOfAServer()
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance(new DbContextOptionsBuilder<NosCoreContext>()
                .UseNosCoreDatabase("Host=localhost;Database=unused").Options).As<DbContextOptions>();
            builder.RegisterModule(new PersistenceModule { LoadsStaticList = static _ => false });
            Container = builder.Build();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void AContextIsCreatedAndDisposed()
        {
            var context = Container.Resolve<Func<DbContext>>()();
            Context = new WeakReference(context);
            context.Dispose();
        }

        private void TheContextCanBeCollected()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Assert.IsFalse(Context.IsAlive);
        }
    }
}
