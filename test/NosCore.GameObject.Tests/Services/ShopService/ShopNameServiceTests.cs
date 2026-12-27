//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Database.Entities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ShopService
{
    [TestClass]
    public class ShopNameServiceTests
    {
        private const int Shopkeeper = 100;

        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            await using var context = World.DbContextBuilder();
            context.Set<I18NQuest>().Add(new I18NQuest { Key = "own", RegionType = RegionType.EN, Text = "Heroes of Fire" });
            context.Set<I18NNpcMonsterTalk>().AddRange(
                new I18NNpcMonsterTalk { Key = "title", RegionType = RegionType.EN, Text = "Dialog title" },
                new I18NNpcMonsterTalk { Key = "title", RegionType = RegionType.DE, Text = "Dialogtitel" });
            context.Set<I18NNpcMonster>().Add(new I18NNpcMonster { Key = "kind", RegionType = RegionType.EN, Text = "Tailor" });
            await context.SaveChangesAsync();
        }

        [TestMethod]
        public async Task AShopWithItsOwnNameShowsIt() => Assert.AreEqual("Heroes of Fire", await NameAsync("own", "title"));

        [TestMethod]
        public async Task AShopWithoutItsOwnNameShowsItsDialogTitle() => Assert.AreEqual("Dialog title", await NameAsync("", "title"));

        [TestMethod]
        public async Task AShopNameIsShownInTheLanguageOfThePlayer() =>
            Assert.AreEqual("Dialogtitel", await NameAsync("", "title", RegionType.DE));

        [TestMethod]
        public async Task AShopWhoseDialogTitleHasNoTextShowsItsNpcName() => Assert.AreEqual("Tailor", await NameAsync("", "unknown"));

        [TestMethod]
        public async Task AnNpcWithoutAShopHasNoShopName()
        {
            var names = await Service("", "title").LoadAsync([Npc(Shopkeeper + 1)]);

            Assert.IsEmpty(names);
        }

        private async Task<string> NameAsync(string ownKey, string titleKey, RegionType language = RegionType.EN) =>
            (await Service(ownKey, titleKey).LoadAsync([Npc(Shopkeeper)]))[Shopkeeper][language];

        private ShopNameService Service(string ownKey, string titleKey)
        {
            World.Inject(new List<ShopDto> { new() { ShopId = 1, MapNpcId = Shopkeeper, NameI18NKey = ownKey } });
            World.Inject(new List<NpcTalkDto> { new() { DialogId = 7, NameI18NKey = titleKey } });
            World.Inject<INpcMonsterCatalog>(new NpcMonsterCatalog([new NpcMonsterDto { NpcMonsterVNum = 1, NameI18NKey = "kind" }]));
            return World.Create<ShopNameService>();
        }

        private static MapNpcDto Npc(int id) => new() { MapNpcId = id, Dialog = 7, VNum = 1 };
    }
}
