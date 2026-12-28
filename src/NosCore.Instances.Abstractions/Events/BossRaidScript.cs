//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using NosCore.Packets.Enumerations;

namespace NosCore.Instances.Abstractions
{
    // A seal raid, won when its boss falls and lost when its clock runs out.
    public abstract class BossRaidScript : RoomScript
    {
        private const byte UsualHudValue = 25;
        private const int LootSpread = 10;
        private const int GoldPiles = 30;
        private const short Gold = 1046;
        private const short TeleportLeverOff = 1137;
        private const short TeleportLeverOn = 1138;
        private static readonly TimeSpan ItemsFly = TimeSpan.FromSeconds(6);
        private static readonly TimeSpan GoldFlies = TimeSpan.FromSeconds(8);

        private static readonly short[] CommonLoot =
        [
            1011, 1013, 1015, 1016, 1021, 1029, 1030, 1092, 1093, 2035, 2036, 2039, 2040, 2043, 2044, 2047, 2048, 2127, 2135, 2136,
            2170
        ];

        private readonly short _boss;
        private Func<(ItemPile[] Items, ItemPile[] Gold)>? _loot;

        protected BossRaidScript(short id, string title, short boss) : base(InstanceDefinitionBuilder.Named(id, title, title))
        {
            _boss = boss;
            Builder.WithBoss(boss);
            Builder.WithRaidHudValue(UsualHudValue);
        }

        // The room the boss waits in: its counter shows the one monster left to hunt.
        protected IRoom BossRoom(short mapVNum, byte x, byte y) => Room(mapVNum, x, y).ClearedAfter(1, _boss);

        // Everyone closer than this to a lever that teleports goes along.
        protected const short LeverReach = 10;

        // A lever that sends whoever stands by it elsewhere in the room, however often it is pulled.
        protected static void TeleportLever(IRoom room, Spot at, Spot to) =>
            room.Switch(at, TeleportLeverOff, TeleportLeverOn)
                .OnSwitchedOn(used => used.Teleport(at, LeverReach, to))
                .OnSwitchedOff(used => used.Teleport(at, LeverReach, to));

        // The first player through a door takes the whole raid into the next room.
        internal override void WayAhead(RoomHandle from, RoomHandle to, Spot arrival) =>
            to.OnEnter(entered => entered.BringEveryoneFrom(from, arrival));

        protected void Teams(byte minimum, byte maximum) => Builder.ForTeams(minimum, maximum);

        // Every member must wear the amulet; one who does not is turned away with the line.
        protected void RequiresWornAmulet(short vNum, Game18NConstString refusal) => Builder.RequiringWornAmulet(vNum, refusal);

        // Each character may win it this many times a day; the lines about it name the raid by the text, or by its boss without one.
        // The item resetBy gives today's wins back.
        protected void WinsPerDay(byte wins, Game18NConstString? named = null, short? resetBy = null) =>
            Builder.LimitedToWinsPerDay(wins, named, resetBy);

        // The last number of the raid's raidbf and raidmbf. At 0 the client draws the counters over the team list.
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

        // Thrown around the cell the boss fell on once the raid is won: the items, then the gold.
        protected void Loot(ItemPile[] items, params ItemPile[] gold) => _loot = () => (items, gold);

        // The raid's own item among common ones, then piles of gold that each hold an amount between the two.
        protected void Loot(short? ownItem, int leastGold, int mostGold) => _loot = () => (DrawItems(ownItem), DrawGold(leastGold, mostGold));

        private static ItemPile[] DrawItems(short? ownItem)
        {
            var own = ownItem is { } vNum ? Enumerable.Repeat(vNum, Random.Shared.Next(1, 4)).ToArray() : [];
            var common = Random.Shared.GetItems(CommonLoot, Random.Shared.Next(14, 22) - own.Length);
            return own.Concat(common).Select(item => new ItemPile(item, 1, 1)).ToArray();
        }

        private static ItemPile[] DrawGold(int least, int most) =>
            Enumerable.Range(0, GoldPiles).Select(_ => new ItemPile(Gold, 1, Random.Shared.Next(least, most + 1))).ToArray();

        private protected override void MonsterKilled(IInstanceRun run, int room, short vNum)
        {
            base.MonsterKilled(run, room, vNum);
            if (vNum != _boss)
            {
                return;
            }

            if (_loot?.Invoke() is var (items, gold))
            {
                run.AfterWin(ItemsFly, won => won.ThrowWhereFell(room, _boss, LootSpread, items));
                run.AfterWin(GoldFlies, won => won.ThrowWhereFell(room, _boss, LootSpread, gold));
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
