//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.PlayerActionLogService
{
    [TestClass]
    public class PlayerActionLogServiceTests
    {
        private TestWorld World;
        private ClientSession Session;
        private ClientSession Partner;
        private NosCore.GameObject.Services.PlayerActionLogService.PlayerActionLogService Log;
        private readonly Guid ItemInstanceId = Guid.NewGuid();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Partner = await World.CreateSessionAsync();
            Log = World.Create<NosCore.GameObject.Services.PlayerActionLogService.PlayerActionLogService>();
        }

        [TestMethod]
        public async Task ARecordedActionWaitsForTheFlush()
        {
            await new Spec("A recorded action is only written to the database by the next flush")
                .When(AnItemIsRecordedAsGivenToThePartner)
                .Then(TheDatabaseShouldHold_Rows, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFlushWritesEveryRecordedAction()
        {
            await new Spec("A flush writes each recorded action with who, where and when")
                .Given(AnItemIsRecordedAsGivenToThePartner)
                .And(GoldIsRecordedAsGivenToThePartner)
                .WhenAsync(Flushing)
                .Then(TheDatabaseShouldHold_Rows, 2)
                .And(TheItemRowShouldNameTheCharacterThePartnerTheMapAndTheTime)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFlushedActionIsNotWrittenTwice()
        {
            await new Spec("A second flush writes nothing the first one already wrote")
                .Given(AnItemIsRecordedAsGivenToThePartner)
                .AndAsync(Flushing)
                .WhenAsync(Flushing)
                .Then(TheDatabaseShouldHold_Rows, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALongCommandIsCutToTheColumn()
        {
            await new Spec("A command line longer than the column keeps its first 255 characters")
                .Given(ACommandOf_CharactersIsRecorded, 300)
                .WhenAsync(Flushing)
                .Then(TheStoredCommandShouldHave_Characters, 255)
                .ExecuteAsync();
        }

        private void AnItemIsRecordedAsGivenToThePartner() =>
            Log.Record(Session.Character, new PlayerAction(PlayerActionType.TradeItemGiven)
            {
                OtherCharacterId = Partner.Character.CharacterId,
                ItemVNum = 1012,
                ItemInstanceId = ItemInstanceId,
                Amount = 7
            });

        private void GoldIsRecordedAsGivenToThePartner() =>
            Log.Record(Session.Character, new PlayerAction(PlayerActionType.TradeGoldGiven)
            {
                OtherCharacterId = Partner.Character.CharacterId,
                Gold = 500
            });

        private void ACommandOf_CharactersIsRecorded(int length) =>
            Log.Record(Session.Character, new PlayerAction(PlayerActionType.CommandUsed) { Command = new string('a', length) });

        private Task Flushing() => Log.FlushAsync();

        private List<PlayerActionLogDto> Rows() => World.PlayerActionLogDao.LoadAll().ToList();

        private void TheDatabaseShouldHold_Rows(int count) => Assert.AreEqual(count, Rows().Count);

        private void TheItemRowShouldNameTheCharacterThePartnerTheMapAndTheTime()
        {
            var row = Rows().Single(r => r.PlayerActionType == PlayerActionType.TradeItemGiven);
            Assert.AreEqual(Session.Character.CharacterId, row.CharacterId);
            Assert.AreEqual(Partner.Character.CharacterId, row.OtherCharacterId);
            Assert.AreEqual(Session.Character.MapInstance.Map.MapId, row.MapId);
            Assert.AreEqual(World.Clock.GetCurrentInstant(), row.Time);
            Assert.AreEqual((short)1012, row.ItemVNum);
            Assert.AreEqual(ItemInstanceId, row.ItemInstanceId);
            Assert.AreEqual((short)7, row.Amount);
        }

        private void TheStoredCommandShouldHave_Characters(int length) =>
            Assert.AreEqual(length, Rows().Single().Command?.Length);
    }
}
