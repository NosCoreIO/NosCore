public class TimeSpace628 : TimeSpaceScript
{
    public TimeSpace628() : base(628, LanguageKey.TIMESPACE_628_TITLE)
    {
        Levels(44, 99);
        Start(9, 11);
        Requires(1012, 1);
        Lives(3);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(500));

        var entrance = Room(4414, 0, 8);
        var passage = Room(4409, 1, 8);
        var firstFight = Room(4405, 2, 8);
        var crossing = Room(4402, 2, 9);
        var junction = Room(4403, 2, 10);
        var secondFight = Room(4409, 3, 10);
        var leverRoom = Room(4416, 4, 10);
        var siege = Room(4414, 1, 10);
        var corridor = Room(4406, 3, 9);
        var guardRoom = Room(4410, 3, 8);
        var thirdFight = Room(4408, 3, 7);
        var hideout = Room(4411, 4, 7);

        entrance.Connect(new(23, 12), passage, new(1, 11), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        var (_, firstFightBack) = passage.Connect(new(23, 11), firstFight, new(1, 12), locked: false, backLocked: true);

        var (firstFightOut, _) = firstFight.Connect(new(12, 23), crossing, new(12, 1), backLocked: false);
        firstFight.Spawn(
            Monster(145).At(15, 12).Bonus().OnDeath(r => r.Spawn(
                Monster(151).At(10, 13).Bonus(),
                Monster(145).At(15, 17).Bonus())),
            Monster(145).At(8, 9).Bonus());
        firstFight.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(firstFightBack, firstFightOut)
                .Say(Game18NConstString.QuickMissionComplete));

        var (crossingEast, _) = crossing.Connect(new(23, 12), corridor, new(1, 12), backLocked: false);
        crossing.Connect(new(12, 23), junction, new(12, 1), locked: false);

        var (_, secondFightBack) = junction.Connect(new(23, 12), secondFight, new(1, 11), locked: false, backLocked: true);
        var (junctionWest, siegeOut) = junction.Connect(new(1, 12), siege, new(23, 12));

        var (secondFightOut, leverRoomBack) = secondFight.Connect(new(23, 11), leverRoom, new(1, 12));
        secondFight.Spawn(
            Monster(146).At(11, 14).Bonus(),
            Monster(146).At(11, 8).Bonus().OnDeath(r => r.Spawn(
                Monster(149).At(16, 11).Bonus())));
        secondFight.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(secondFightOut, secondFightBack)
                .Say(Game18NConstString.QuickMissionComplete));

        leverRoom.Lever(new(18, 12))
            .OnUse(r => r
                .Spawn(
                    Monster(146).At(15, 16).Bonus().OnDeath(r => r.Spawn(
                        Monster(153).At(12, 12).Bonus(),
                        Monster(146).At(8, 16),
                        Monster(146).At(14, 8).Bonus())),
                    Monster(146).At(8, 8).Bonus())
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES));
        leverRoom.OnCleared(r => r
            .OpenDoor(leverRoomBack, junctionWest)
            .Say(Game18NConstString.QuickMissionComplete));

        siege.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(200)))
            .Every(TimeSpan.FromSeconds(30), r => r
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(Monster(145).Anywhere().Count(3), Monster(151).Anywhere()))
            .OnClockOut(r => r
                .OpenDoor(siegeOut, crossingEast)
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, guardRoomBack) = corridor.Connect(new(12, 1), guardRoom, new(12, 23), locked: false, backLocked: true);

        var (guardRoomOut, thirdFightBack) = guardRoom.Connect(new(12, 1), thirdFight, new(12, 23));
        guardRoom.Spawn(
            Monster(149).At(9, 5).Bonus(),
            Monster(146).At(8, 7).OnDeath(r => r.Spawn(
                Monster(146).At(15, 7).OnDeath(r => r.Spawn(
                    Monster(149).At(15, 5).Bonus())),
                Monster(146).At(17, 9).Bonus().OnDeath(r => r.Spawn(
                    Monster(152).At(6, 12).OnDeath(r => r.Spawn(
                        Monster(152).At(10, 14).Bonus(),
                        Monster(152).At(14, 14).OnDeath(r => r.Spawn(
                            Monster(152).At(18, 13).Bonus())))))))),
            Monster(146).At(7, 9));
        guardRoom.Lever(new(10, 10))
            .OnUse(r => r.OpenDoor(guardRoomBack, guardRoomOut));

        var (thirdFightOut, hideoutBack) = thirdFight.Connect(new(23, 12), hideout, new(1, 11));
        thirdFight.Spawn(
            Monster(146).At(18, 17).Bonus(),
            Monster(146).At(11, 12).Bonus().OnDeath(r => r.Spawn(
                Monster(146).At(9, 11),
                Monster(146).At(15, 18).Bonus(),
                Monster(149).At(17, 11).Bonus())));
        thirdFight.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(thirdFightOut, thirdFightBack)
                .Say(Game18NConstString.QuickMissionComplete));

        var hideoutExit = hideout.Exit(new(23, 11));
        hideout.Spawn(Npc(389).At(14, 11));
        hideout.Spawn(
            Monster(146).At(19, 17).Bonus().OnDeath(r => r.Spawn(
                Monster(149).At(9, 7),
                Monster(149).At(20, 6).Bonus().OnDeath(r => r.Spawn(
                    Monster(152).At(11, 6).Bonus(),
                    Monster(152).At(18, 6).Bonus(),
                    Monster(152).At(20, 16).Bonus())))),
            Monster(146).At(19, 5).Bonus(),
            Monster(146).At(9, 5).Bonus());
        hideout.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(hideoutExit)
                .OpenDoor(hideoutBack)
                .Say(Game18NConstString.QuickMissionComplete));
    }
}

return new TimeSpace628();
