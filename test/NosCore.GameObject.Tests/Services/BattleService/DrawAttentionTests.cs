//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Strobe Shield (card 4249) carries BCard 63/11 with an interval of 1, every two seconds.
    [TestClass]
    public class DrawAttentionTests
    {
        private const short NoticeRange = 5;

        private TestWorld World;
        private ClientSession _bearer;
        private ClientSession _friend;
        private IAggroService _aggro;
        private BuffService _buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _bearer = await PlayerAtAsync(10, 10);
            _friend = await PlayerAtAsync(10, 11);
            World.UseReal<IAggroService, AggroService>();
            _aggro = World.Create<IAggroService>();
            World.Inject(new InlineGameEvents<AttentionDrawnEvent>(World.Create<TauntOnAttentionDrawnHandler>().Handle).Object);
            _buffs = World.Create<BuffService>();
        }

        [TestMethod]
        public async Task AMonsterFightingAFriendTurnsOnTheBearerEveryTwoSeconds()
        {
            var monster = MonsterAt(10, 14, isHostile: true);
            _aggro.AddThreat(monster, _friend.Character, 500);

            await HoldAsync();
            var whenItLands = Target(monster);
            await PassAsync(2);
            var afterTwoSeconds = Target(monster);
            _aggro.Clear(monster);
            _aggro.AddThreat(monster, _friend.Character, 500);
            await PassAsync(2);

            Assert.AreEqual((_friend.Character.VisualId, _bearer.Character.VisualId, _bearer.Character.VisualId),
                (whenItLands, afterTwoSeconds, Target(monster)));
        }

        [TestMethod]
        public async Task OnlyMonstersThatCouldNoticeTheBearerCome()
        {
            var near = MonsterAt(10, 15, isHostile: true);
            var far = MonsterAt(10, 16, isHostile: true);

            await HoldAsync();
            await PassAsync(2);

            Assert.AreEqual((_bearer.Character.VisualId, 0L), (Target(near), Target(far)));
        }

        [TestMethod]
        public async Task APeacefulMonsterComesOnlyFromAFight()
        {
            var fighting = MonsterAt(10, 12, isHostile: false);
            var idle = MonsterAt(12, 10, isHostile: false);
            _aggro.AddThreat(fighting, _friend.Character, 500);

            await HoldAsync();
            await PassAsync(2);

            Assert.AreEqual((_bearer.Character.VisualId, 0L), (Target(fighting), Target(idle)));
        }

        private long Target(MonsterComponentBundle monster) => _aggro.Current(monster).TargetVisualId;

        private async Task<ClientSession> PlayerAtAsync(short x, short y)
        {
            var session = await World.CreateSessionAsync();
            session.Character.PositionX = x;
            session.Character.PositionY = y;
            return session;
        }

        private MonsterComponentBundle MonsterAt(short x, short y, bool isHostile) => World.GetBaseMap(TestWorld.TestMapId)
            .SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000, NoticeRange = NoticeRange, IsHostile = isHostile }, x, y, false);

        private Task HoldAsync() => _buffs.ApplyAsync(_bearer.Character, new CardDto { CardId = 4249, Duration = 150 },
            [new BCardDto
            {
                Type = BCardEffect.FocusEnemyAttentionSkillFocusEnemyAttention.Type(),
                SubType = BCardEffect.FocusEnemyAttentionSkillFocusEnemyAttention.SubType(),
                ThirdData = 1,
            }], null);

        private async Task PassAsync(int seconds)
        {
            World.Clock.Advance(Duration.FromSeconds(seconds));
            await _buffs.TickAsync(_bearer.Character);
        }
    }
}
