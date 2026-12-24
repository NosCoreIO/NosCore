//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Packets.Enumerations;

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

        // Every member must wear the amulet; one who does not is turned away with the line.
        protected void RequiresWornAmulet(short vNum, Game18NConstString refusal) => Builder.RequiringWornAmulet(vNum, refusal);

        // Each character may win it this many times a day; the lines about it name the raid by the text, or by its boss without one.
        // The item resetBy gives today's wins back.
        protected void WinsPerDay(byte wins, Game18NConstString? named = null, short? resetBy = null) =>
            Builder.LimitedToWinsPerDay(wins, named, resetBy);

        // The last number of the raid's raidbf and raidmbf.
        protected void HudValue(byte value) => Builder.WithRaidHudValue(value);

        // What a raid helper, a winner above the recommended level, receives instead of the reward.
        protected void HelperReward(short vNum, short amount) => Builder.WithHelperReward(vNum, amount);

        // raidfPackets: false keeps the ordinary team packets.
        protected void InAct6(bool raidfPackets = true) => Builder.InAct6(raidfPackets);

        // Opens the way, telling the run a door has opened, once the room is cleared and every lever has been used,
        // whichever comes last.
        protected static void Gate(IRoom room, IPortal way, params IButton[] levers) => Gate(room, [way], true, levers);

        // The same for several ways that open together.
        protected static void Gate(IRoom room, IPortal[] ways, params IButton[] levers) => Gate(room, ways, true, levers);

        // The same, opening the way without a word.
        protected static void QuietGate(IRoom room, IPortal way, params IButton[] levers) => Gate(room, [way], false, levers);

        private static void Gate(IRoom room, IPortal[] ways, bool announced, IButton[] levers)
        {
            room.OnCleared(cleared =>
            {
                if (levers.All(cleared.WasUsed))
                {
                    Open(cleared, ways, announced);
                }
            });
            foreach (var lever in levers)
            {
                lever.OnUse(used =>
                {
                    if (used.WasCleared(room) && levers.All(used.WasUsed) && !ways.All(used.IsOpen))
                    {
                        Open(used, ways, announced);
                    }
                });
            }
        }

        private static void Open(RoomEvent at, IPortal[] ways, bool announced)
        {
            if (announced)
            {
                at.OpenDoor(ways);
            }
            else
            {
                at.Unlock(ways);
            }
        }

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
