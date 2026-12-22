//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Instances.Abstractions
{
    // A seal raid, won when its boss falls and lost when its clock runs out.
    public abstract class BossRaidScript : RoomScript
    {
        private readonly short _boss;
        private (int Spread, ItemPile[] Piles)? _loot;

        protected BossRaidScript(short id, string title, short boss) : base(InstanceDefinitionBuilder.Named(id, title, title))
        {
            _boss = boss;
            Builder.WithBoss(boss);
        }

        protected void Teams(byte minimum, byte maximum) => Builder.ForTeams(minimum, maximum);

        // Each character may win it this many times a day.
        protected void WinsPerDay(byte wins) => Builder.LimitedToWinsPerDay(wins);

        // The last number of the raid's raidbf and raidmbf.
        protected void HudValue(byte value) => Builder.WithRaidHudValue(value);

        // Thrown up to spread cells around the cell the boss falls on.
        protected void Loot(int spread, params ItemPile[] piles) => _loot = (spread, piles);

        private protected override void MonsterKilled(IInstanceRun run, int room, short vNum)
        {
            base.MonsterKilled(run, room, vNum);
            if (vNum != _boss)
            {
                return;
            }

            if (_loot is var (spread, piles))
            {
                run.ThrowWhereFell(room, _boss, spread, piles);
            }

            run.Succeed();
        }

        private protected override void TimedOut(IInstanceRun run)
        {
            base.TimedOut(run);
            run.Fail();
        }
    }
}
