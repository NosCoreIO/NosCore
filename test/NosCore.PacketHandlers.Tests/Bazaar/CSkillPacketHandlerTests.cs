//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.PacketHandlers.Bazaar;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.PacketHandlers.Tests.Bazaar
{
    [TestClass]
    public class CSkillPacketHandlerTests
    {
        private TestWorld World;
        private CSkillPacketHandler CskillPacketHandler;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.StaticBonusList = new List<StaticBonusDto>();
            CskillPacketHandler = World.Create<CSkillPacketHandler>();
        }

        [TestMethod]
        public async Task OpeningBazaarWhileInShopShouldBeIgnored()
        {
            await new Spec("Opening bazaar while in shop should be ignored")
                .Given(CharacterIsInShop)
                .WhenAsync(OpeningBazaarViaMiddleware)
                .Then(NoPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OpeningBazaarWithoutMedalShouldShowInfo()
        {
            await new Spec("Opening bazaar without medal should show info")
                .WhenAsync(OpeningBazaar)
                .Then(ShouldReceiveMedalRequiredMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OpeningBazaarWithMedalShouldSucceed()
        {
            await new Spec("Opening bazaar with medal should succeed")
                .Given(CharacterHasBazaarMedal)
                .WhenAsync(OpeningBazaar)
                .Then(NoErrorShouldOccur)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMedalBazaarStaysUsableAwayFromAnyNpc()
        {
            await new Spec("A bazaar opened with a medal is usable without any NPC nearby")
                .Given(CharacterHasBazaarMedal)
                .WhenAsync(OpeningBazaar)
                .And(CharacterWalksTo_, (short)30, (short)30)
                .Then(TheBazaarShouldBeUsable_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OpeningTheBazaarWithAMedalStandsASittingPlayerUp()
        {
            await new Spec("Opening the bazaar with a medal stands a sitting player up")
                .Given(CharacterHasBazaarMedal)
                .And(CharacterIsSitting)
                .WhenAsync(OpeningBazaar)
                .Then(CharacterShouldBeStanding)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutAMedalTheBazaarStaysClosed()
        {
            await new Spec("Without a medal the bazaar skill opens nothing")
                .WhenAsync(OpeningBazaar)
                .Then(TheBazaarShouldBeUsable_, false)
                .ExecuteAsync();
        }

        private void CharacterIsSitting() => Session.Character.IsSitting = true;

        private void CharacterShouldBeStanding() => Assert.IsFalse(Session.Character.IsSitting);

        private void CharacterWalksTo_(short x, short y) => Session.WalkTo(x, y);

        private void TheBazaarShouldBeUsable_(bool usable) =>
            Assert.AreEqual(usable, World.NpcDialogService.IsOpen(Session.Character, NpcDialogWindow.Bazaar));

        private void CharacterIsInShop()
        {
            Session.Character.Occupation = OccupationState.KeepingShop;
        }

        private async Task OpeningBazaarViaMiddleware()
        {
            await Session.HandlePacketsAsync(new[] { new CSkillPacket() });
        }

        private void NoPacketShouldBeSent()
        {
            Assert.IsNull(Session.LastPackets.FirstOrDefault());
        }

        private async Task OpeningBazaar()
        {
            await CskillPacketHandler.ExecuteAsync(new CSkillPacket(), Session);
        }

        private void ShouldReceiveMedalRequiredMessage()
        {
            var packet = (InfoiPacket?)Session.LastPackets.FirstOrDefault(s => s is InfoiPacket);
            Assert.IsTrue(packet?.Message == Game18NConstString.NosMerchantMedaleAllowPlayerToUseNosbazarOnAllGeneralMaps);
        }

        private void CharacterHasBazaarMedal()
        {
            Session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                StaticBonusType = StaticBonusType.BazaarMedalGold
            });
        }

        private void NoErrorShouldOccur()
        {
            // Test passes if no exception is thrown
        }
    }
}
