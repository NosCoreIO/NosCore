public class TimeSpace529 : TimeSpaceScript
{
    private static readonly TimeSpan HalfMinute = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan OneMinute = TimeSpan.FromSeconds(60);

    public TimeSpace529() : base(529, LanguageKey.TIMESPACE_529_TITLE)
    {
        Levels(65, 99);
        Start(12, 22);
        Requires(1012, 10);
        Lives(3);
        Clock(TimeSpan.FromSeconds(2000));
        GoldPerKill(208m);

        var entrance = Room(4631, 5, 10);
        var hall = Room(4639, 5, 9);
        var westHall = Room(4637, 4, 9);
        var westDen = Room(4630, 3, 9);
        var westPassage = Room(4631, 4, 8);
        var northBend = Room(4634, 4, 7);
        var crossing = Room(4637, 5, 7);
        var eastBend = Room(4635, 6, 7);
        var eastPassage = Room(4631, 6, 8);
        var eastHall = Room(4637, 6, 9);
        var siege = Room(4630, 7, 9);
        var lair = Room(4631, 5, 6);

        entrance.Connect(new(14, 4), hall, new(22, 38), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        hall.Connect(new(4, 18), westHall, new(41, 24), locked: false);
        hall.Connect(new(41, 19), eastHall, new(4, 23), locked: false);

        var (_, westDenOut) = westHall.Connect(new(4, 23), westDen, new(42, 14), locked: false, backLocked: true);
        var (_, westPassageBack) = westHall.Connect(new(24, 4), westPassage, new(14, 42), locked: false, backLocked: true);

        // The basilisk's fall ends the fight, whoever else is still standing.
        westDen.Spawn(
                Monster(484).At(27, 10),
                Monster(476).At(17, 13),
                Monster(494).At(21, 14))
            .ClearedAfter(1, 494)
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(westDenOut)
                .Say(Game18NConstString.QuickMissionComplete));

        var (westPassageOut, northBendBack) = westPassage.Connect(new(14, 4), northBend, new(15, 41));
        westPassage.Spawn(
                Monster(484).At(16, 37),
                Monster(484).At(12, 26).OnDeath(r => r.Spawn(
                    Monster(484).At(6, 20).OnDeath(s => s.Spawn(Monster(470).At(11, 21))),
                    Monster(470).At(16, 35))))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(westPassageBack, westPassageOut)
                .Say(Game18NConstString.QuickMissionComplete));

        var (northBendOut, _) = northBend.Connect(new(35, 16), crossing, new(4, 23), backLocked: false);
        northBend.Spawn(
                Monster(476).At(19, 21),
                Monster(467).At(18, 12).OnDeath(r => r.Spawn(
                    Monster(467).At(14, 40),
                    Monster(476).At(14, 23).OnDeath(s => s.Spawn(
                        Monster(467).At(16, 33),
                        Monster(467).At(18, 19))))))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(northBendBack, northBendOut)
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, eastBendBack) = crossing.Connect(new(41, 24), eastBend, new(4, 15), locked: false, backLocked: true);
        var (crossingOut, lairBack) = crossing.Connect(new(24, 4), lair, new(14, 42));

        crossing.OnCleared(r => r
            .OpenDoor(crossingOut)
            .Say(Game18NConstString.QuickMissionComplete));

        var (eastBendOut, eastPassageBack) = eastBend.Connect(new(29, 35), eastPassage, new(14, 4));
        eastBend.Spawn(
                Monster(484).At(25, 14),
                Monster(476).At(6, 14).OnDeath(r => r.Spawn(
                    Monster(467).At(36, 35).OnDeath(s => s.Spawn(Monster(476).At(8, 8))),
                    Monster(467).At(35, 30).OnDeath(s => s.Spawn(
                        Monster(484).At(15, 16),
                        Monster(484).At(27, 28))))),
                Monster(467).At(35, 36))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(eastBendBack, eastBendOut)
                .Say(Game18NConstString.QuickMissionComplete));

        var (eastPassageOut, _) = eastPassage.Connect(new(14, 42), eastHall, new(24, 4), backLocked: false);
        eastPassage.Spawn(
                Monster(470).At(14, 22),
                Monster(484).At(18, 12).OnDeath(r => r.Spawn(Monster(484).At(7, 21))),
                Monster(484).At(14, 28).OnDeath(r => r.Spawn(
                    Monster(484).At(15, 12),
                    Monster(470).At(12, 32))))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(eastPassageBack, eastPassageOut)
                .Say(Game18NConstString.QuickMissionComplete));

        var killFights = new[] { westDen, westPassage, northBend, eastBend, eastPassage };
        // Holding out until the clock runs down is the fight: the basilisk's fall does not end it.
        var (_, siegeBack) = eastHall.Connect(new(41, 24), siege, new(4, 14), locked: false, backLocked: true);
        siege.Spawn(Monster(493).At(23, 13))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(320)))
            .Every(HalfMinute, r => Reinforce(r, 476), times: 5)
            .Every(HalfMinute, r => Reinforce(r, 467), from: TimeSpan.FromSeconds(180), times: 4)
            .Every(HalfMinute, r => Reinforce(r, 467, 484), from: TimeSpan.FromSeconds(300), times: 1)
            .OnClockOut(r =>
            {
                r.OpenDoor(siegeBack)
                    .Say(Game18NConstString.QuickMissionComplete)
                    .Dismiss();
                if (Array.TrueForAll(killFights, r.WasCleared))
                {
                    HoldCrossingFightOnceAllWon(r.In(crossing));
                }
            });

        // The crossing stands empty on the way through and holds its fight once every other one is won;
        // the siege is won when its clock runs out, which opens its door back.
        void HoldCrossingFightOnceAllWon(RoomEvent atCrossing)
        {
            atCrossing
                .Spawn(
                    Monster(484).At(37, 23).OnDeath(s => s.Spawn(Monster(470).At(22, 22))),
                    Monster(470).At(23, 18).OnDeath(s => s.Spawn(
                        Monster(484).At(15, 23),
                        Monster(484).At(21, 28))))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES);
        }

        OnAllCleared(killFights, r =>
        {
            if (r.In(crossing).IsOpen(siegeBack))
            {
                HoldCrossingFightOnceAllWon(r.In(crossing));
            }
        });

        var exit = lair.Exit(new(14, 4));
        lair.Spawn(Monster(495).At(14, 19))
            .OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(440)))
            .Every(OneMinute, r => Reinforce(r, 476), times: 3)
            .Every(OneMinute, r => Reinforce(r, 484), from: TimeSpan.FromSeconds(180), times: 2)
            .Every(OneMinute, r => Reinforce(r, 467), from: TimeSpan.FromSeconds(300), times: 1)
            .Every(OneMinute, r => Reinforce(r, 470), from: TimeSpan.FromSeconds(360), times: 1)
            .OnClockOut(r => r
                .OpenDoor(exit)
                .OpenDoor(lairBack)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dismiss());
    }

    private static void Reinforce(RoomEvent room, params short[] vNums) => room
        .Spawn(Array.ConvertAll(vNums, vNum => Monster(vNum).Anywhere()))
        .Say(Game18NConstString.EnemiesReinforcements);
}

return new TimeSpace529();
