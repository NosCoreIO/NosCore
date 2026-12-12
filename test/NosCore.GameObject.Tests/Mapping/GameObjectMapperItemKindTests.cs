//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.GameObject.Mapping;
using NosCore.Tests.Shared;
using System;
using System.Linq;
using System.Reflection;

namespace NosCore.GameObject.Tests.Mapping
{
    // GameObjectMapper lists the item row kinds by hand in three places; a kind missing from
    // one of them would fall back to the plain item copy and silently drop its own columns.
    [TestClass]
    public class GameObjectMapperItemKindTests
    {
        private static readonly Type[] Kinds = typeof(ItemInstanceDto).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ItemInstanceDto).IsAssignableFrom(t))
            .ToArray();

        [TestMethod]
        public void EveryItemRowKindIsCopiedAsItself()
        {
            var lost = Kinds
                .Where(kind => GameObjectMapper.CopyItemInstance((IItemInstanceDto)Activator.CreateInstance(kind).NotNull())
                    .GetType() != kind)
                .Select(kind => kind.Name)
                .ToList();

            Assert.AreEqual(0, lost.Count, string.Join(", ", lost));
        }

        [TestMethod]
        public void EveryItemRowKindHasItsOwnCopyTo()
        {
            var missing = Kinds
                .Where(kind => typeof(GameObjectMapper).GetMethod(nameof(GameObjectMapper.CopyTo),
                    BindingFlags.Static | BindingFlags.NonPublic, [kind, kind]) is null)
                .Select(kind => kind.Name)
                .ToList();

            Assert.AreEqual(0, missing.Count, string.Join(", ", missing));
        }
    }
}
