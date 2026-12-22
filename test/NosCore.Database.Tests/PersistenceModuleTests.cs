//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Autofac;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Database.Hosting;
using SpecLight;
using System;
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
