//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Dao;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Audit;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.WebApi.Controllers;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace NosCore.WebApi.Tests.ApiTests
{
    [TestClass]
    public class PlayerActionLogControllerTests
    {
        private static readonly Instant Morning = Instant.FromUtc(2026, 12, 22, 8, 0);
        private static readonly Instant Noon = Instant.FromUtc(2026, 12, 22, 12, 0);
        private static readonly Instant Evening = Instant.FromUtc(2026, 12, 22, 18, 0);
        private readonly Guid SwordInstanceId = Guid.NewGuid();

        private TestWorld World;
        private ClientSession Viewer;
        private ClientSession Player;
        private ClientSession Partner;
        private PlayerActionLogController Controller;
        private IActionResult Result;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Viewer = await World.CreateSessionAsync();
            Player = await World.CreateSessionAsync();
            Partner = await World.CreateSessionAsync();
            Controller = new PlayerActionLogController(
                new PlayerActionLogSearch(World.PlayerActionLogDao, World.CharacterDao), World.AccountDao)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(
                            [new Claim(ClaimTypes.NameIdentifier, Viewer.Account.Name)], "test"))
                    }
                }
            };

            Assert.IsTrue(await World.PlayerActionLogDao.TryInsertOrUpdateAsync(new List<PlayerActionLogDto>
            {
                new()
                {
                    CharacterId = Player.Character.CharacterId, PlayerActionType = PlayerActionType.NpcShopBought,
                    Time = Morning, MapId = 1, ItemVNum = 1, Amount = 1, Gold = 500, ItemInstanceId = SwordInstanceId
                },
                new()
                {
                    CharacterId = Player.Character.CharacterId, PlayerActionType = PlayerActionType.TradeItemGiven,
                    Time = Noon, MapId = 1, ItemVNum = 1, Amount = 1, ItemInstanceId = SwordInstanceId,
                    OtherCharacterId = Partner.Character.CharacterId
                },
                new()
                {
                    CharacterId = Partner.Character.CharacterId, PlayerActionType = PlayerActionType.ItemDropped,
                    Time = Evening, MapId = 1, ItemVNum = 1, Amount = 1, ItemInstanceId = SwordInstanceId
                },
                new()
                {
                    CharacterId = Player.Character.CharacterId, PlayerActionType = PlayerActionType.CommandUsed,
                    Time = Evening, MapId = 1, Command = "$Gold 1000"
                }
            }));
        }

        [TestMethod]
        public async Task AGameMasterSeesThePlayersActionsNewestFirst()
        {
            await new Spec("A game master sees what the player did and received, newest first, with both names")
                .GivenAsync(TheViewerIs_, AuthorityType.GameMaster)
                .WhenAsync(SearchingFor_, new PlayerActionLogQuery { CharacterName = PlayerName })
                .Then(TheRowsShouldBe_, new[]
                {
                    PlayerActionType.CommandUsed, PlayerActionType.TradeItemGiven, PlayerActionType.NpcShopBought
                })
                .And(TheTradeRowShouldNameBothCharacters)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ActionsAThirdPartyRecordedAboutThePlayerAreIncluded()
        {
            await new Spec("Searching the partner shows the trade the player recorded with them")
                .GivenAsync(TheViewerIs_, AuthorityType.GameMaster)
                .WhenAsync(SearchingFor_, new PlayerActionLogQuery { CharacterId = PartnerId })
                .Then(TheRowsShouldBe_, new[] { PlayerActionType.ItemDropped, PlayerActionType.TradeItemGiven })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemCanBeFollowedAcrossPlayers()
        {
            await new Spec("Searching by item instance follows one item from shop to trade to the ground")
                .GivenAsync(TheViewerIs_, AuthorityType.GameMaster)
                .WhenAsync(SearchingFor_, new PlayerActionLogQuery { ItemInstanceId = SwordInstanceId })
                .Then(TheRowsShouldBe_, new[]
                {
                    PlayerActionType.ItemDropped, PlayerActionType.TradeItemGiven, PlayerActionType.NpcShopBought
                })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TimeActionAndItemFiltersNarrowTheResult()
        {
            await new Spec("A time window, action types and an item vnum together keep only the rows that match all")
                .GivenAsync(TheViewerIs_, AuthorityType.GameMaster)
                .WhenAsync(SearchingFor_, new PlayerActionLogQuery
                {
                    From = Morning.Plus(Duration.FromMinutes(1)).ToDateTimeOffset(),
                    To = Evening.ToDateTimeOffset(),
                    Type = [PlayerActionType.TradeItemGiven, PlayerActionType.NpcShopBought],
                    ItemVNum = 1
                })
                .Then(TheRowsShouldBe_, new[] { PlayerActionType.TradeItemGiven })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakeLimitsThePage()
        {
            await new Spec("Skip and take page through the rows")
                .GivenAsync(TheViewerIs_, AuthorityType.GameMaster)
                .WhenAsync(SearchingFor_, new PlayerActionLogQuery { CharacterId = PlayerId, Skip = 1, Take = 1 })
                .Then(TheRowsShouldBe_, new[] { PlayerActionType.TradeItemGiven })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AModeratorIsRefused()
        {
            await new Spec("An account below game master cannot read the log")
                .GivenAsync(TheViewerIs_, AuthorityType.Moderator)
                .WhenAsync(SearchingFor_, new PlayerActionLogQuery { CharacterId = PlayerId })
                .Then(TheRequestShouldBeForbidden)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAccountDemotedSinceSigningInIsRefused()
        {
            await new Spec("The rank is read from the account, not from the token it signed in with")
                .GivenAsync(TheViewerIs_, AuthorityType.GameMaster)
                .AndAsync(TheViewerIsDemotedToAPlayer)
                .WhenAsync(SearchingFor_, new PlayerActionLogQuery { CharacterId = PlayerId })
                .Then(TheRequestShouldBeForbidden)
                .ExecuteAsync();
        }

        private string PlayerName => Player.Character.Name;

        private long PlayerId => Player.Character.CharacterId;

        private long PartnerId => Partner.Character.CharacterId;

        private async Task TheViewerIs_(AuthorityType authority)
        {
            var account = Viewer.Account;
            account.Authority = authority;
            await World.AccountDao.TryInsertOrUpdateAsync(account).OrThrowAsync();
        }

        private Task TheViewerIsDemotedToAPlayer() => TheViewerIs_(AuthorityType.User);

        private async Task SearchingFor_(PlayerActionLogQuery query) => Result = await Controller.SearchAsync(query);

        private List<PlayerActionLogRow> Rows() =>
            (List<PlayerActionLogRow>)((OkObjectResult)Result).Value.NotNull();

        private void TheRowsShouldBe_(PlayerActionType[] expected) =>
            CollectionAssert.AreEqual(expected, Rows().Select(r => r.Action).ToList());

        private void TheTradeRowShouldNameBothCharacters()
        {
            var trade = Rows().Single(r => r.Action == PlayerActionType.TradeItemGiven);
            Assert.AreEqual(Player.Character.Name, trade.CharacterName);
            Assert.AreEqual(Partner.Character.Name, trade.OtherCharacterName);
            Assert.AreEqual(Noon.ToDateTimeOffset(), trade.Time);
        }

        private void TheRequestShouldBeForbidden() => Assert.IsInstanceOfType<ForbidResult>(Result);
    }
}
