//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System;

namespace NosCore.Instances.Abstractions
{
    // A Glacernon boss raid: an hour-long run over an entrance room and the boss's lair. The boss door opens
    // half an hour in, and from then on more guards join the boss every minute and a half.
    public abstract class Act4BossRaidScript : InstanceScript
    {
        // No trace shows how far these raids throw their loot.
        private const int LootSpread = 4;
        private static readonly TimeSpan Length = TimeSpan.FromHours(1);
        private static readonly TimeSpan BossDoorOpens = TimeSpan.FromMinutes(30);
        private static readonly TimeSpan GuardsEvery = TimeSpan.FromSeconds(90);

        private static readonly ItemPile[] Loot =
        [
            new(1046, 20, 20000),
            new(2027, 10, 5),
            new(1019, 5, 1),
            new(1009, 5, 3),
            new(1011, 5, 3),
        ];

        private readonly Spot _start;
        private readonly short _boss;
        private readonly Spot _bossAt;
        private readonly Spot _bossDoor;

        protected Act4BossRaidScript(short id, string title, short entranceMap, short lairMap, Spot start,
            Spot bossDoor, short boss, Spot bossAt, short reward)
        {
            _start = start;
            _boss = boss;
            _bossAt = bossAt;
            _bossDoor = bossDoor;
            Definition = InstanceDefinitionBuilder.Named(id, title, title)
                .ForLevels(60, 99)
                .StartingAt(start.X, start.Y)
                .WithRoom(entranceMap, out var entrance)
                .WithRoom(lairMap, out var lair)
                .WithReward(reward, 1, 50, randomRare: true)
                .Build();
            Entrance = entrance;
            Lair = lair;
        }

        protected int Entrance { get; }

        protected int Lair { get; }

        // The monsters waiting in the entrance room.
        protected abstract void SummonEntrance(IInstanceRun run);

        // Where the boss door lets players into the lair.
        protected abstract Spot LairEntry(IInstanceRun run);

        // One wave of guards joining the boss.
        protected abstract MonsterSpawn[] Guards(IInstanceRun run);

        // Every family's run follows the hour the raid stays open, however late the family comes in.
        public override void OnFirstEnter(IInstanceRun run)
        {
            run.StartClock(Length - run.Elapsed);
            run.SpawnWayOut(Entrance, _start);
            SummonEntrance(run);
            run.Summon(Lair, new MonsterSpawn(_boss, _bossAt));
            run.At(BossDoorOpens, r => r.SpawnPortal(Entrance, _bossDoor, Lair, LairEntry(r), locked: false));
            for (var at = BossDoorOpens; at < Length; at += GuardsEvery)
            {
                if (at < run.Elapsed)
                {
                    continue;
                }

                run.At(at, r =>
                {
                    r.Message(Game18NConstString.EnemiesReinforcements);
                    r.Summon(Lair, Guards(r));
                });
            }
        }

        public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
        {
            if (vNum != _boss)
            {
                return;
            }

            run.Message(Game18NConstString.CongratulationsKilledTheBoss);
            run.Throw(Lair, _bossAt, LootSpread, Loot);
            run.Succeed();
        }

        public override void OnTimeout(IInstanceRun run) => run.Fail();

        protected static MonsterSpawn[] Pack(short vNum, params (short X, short Y)[] spots) =>
            Array.ConvertAll(spots, s => new MonsterSpawn(vNum, new Spot(s.X, s.Y)));
    }
}
