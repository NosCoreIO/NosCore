//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.GroupService
{
    [TestClass]
    public class GroupBarTests
    {
        private TestWorld World;
        private ClientSession _member;
        private ClientSession _other;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _member = await World.CreateSessionAsync();
            _other = await World.CreateSessionAsync();
        }

        [TestMethod]
        public void AMemberBarCarriesTheTimedBuffsWithTheirLevel()
        {
            Buff(116, isStatic: false);
            Buff(131, isStatic: true);

            var buff = Bar().Buffs.NotNull().Single().NotNull();
            Assert.AreEqual((short)116, buff.CardId);
            Assert.AreEqual((byte)76, buff.Level);
        }

        [TestMethod]
        public void AMemberBarShowsTheMorphOnlyWhileTransformed()
        {
            _member.Character.Morph = 2;

            Assert.AreEqual((short)0, Bar().Morph);

            _member.Character.Transform();

            Assert.AreEqual((short)2, Bar().Morph);
        }

        [TestMethod]
        public void AMemberBarCarriesTheCurrentHpAndMp()
        {
            _member.Character.Hp = 40;
            _member.Character.Mp = 30;

            var bar = Bar();

            Assert.AreEqual(40, bar.HpLoad);
            Assert.AreEqual(30, bar.MpLoad);
        }

        [TestMethod]
        public void APlayersOwnBarsAreNotOnTheirPanel()
        {
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            _member.Character.JoinGroup(group);
            _other.Character.JoinGroup(group);

            Assert.AreEqual(_other.Character.VisualId, _member.Character.GenerateMemberBars().Single().VisualId);
        }

        private PstPacket Bar()
        {
            var group = new Group(GroupType.Group, World.SessionGroupFactory) { GroupId = new IdService<Group>(1).GetNextId() };
            group.JoinGroup(_member.Character);
            group.JoinGroup(_other.Character);
            return group.GeneratePst().Single(bar => bar.VisualId == _member.Character.VisualId);
        }

        private void Buff(short cardId, bool isStatic) =>
            _member.Character.BuffState().NotNull()[cardId] = new BuffInstance(cardId, BuffType.Good, null,
                Instant.MinValue, Instant.MaxValue, Array.Empty<BCardDto>(), Static: isStatic) { CasterLevel = 76 };
    }
}
