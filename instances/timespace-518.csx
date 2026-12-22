public class TimeSpace518 : TimeSpaceScript
{
    public TimeSpace518() : base(518, LanguageKey.TIMESPACE_518_TITLE)
    {
        Levels(25, 99);
        Start(11, 11);
        Lives(1);
        Clock(TimeSpan.FromSeconds(600));
        GoldPerKill(60);
        Reputation(50);

        var entrance = Room(4202, 0, 7);
        var hall = Room(4200, 1, 7);
        var northWing = Room(4208, 1, 6);
        var mimicRoom = Room(4213, 2, 6);
        var northPassage = Room(4213, 3, 6);
        var emptyPassage = Room(4213, 4, 6);
        var northCorner = Room(4209, 5, 6);
        var eastPassage = Room(4214, 5, 7);
        var bonusRoom = Room(4200, 4, 7);
        var crossing = Room(4200, 4, 8);
        var southCentre = Room(4200, 3, 8);
        var demonRoom = Room(4200, 2, 8);
        var westWing = Room(4212, 1, 8);
        var westCentre = Room(4200, 2, 7);
        var centre = Room(4200, 3, 7);
        var eastWing = Room(4214, 5, 8);
        var huntRoom = Room(4210, 5, 9);
        var exitRoom = Room(4200, 4, 9);
        var trap = Room(4211, 3, 9);
        var impRoom = Room(4211, 2, 9);
        var leverRoom = Room(4207, 1, 9);

        entrance.Connect(new(28, 15), hall, new(1, 15), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        hall.Connect(new(14, 1), northWing, new(14, 28), locked: false);
        hall.Connect(new(28, 15), westCentre, new(1, 15), locked: false);
        hall.Connect(new(14, 28), westWing, new(14, 1), locked: false);

        var (_, mimicRoomWest) = northWing.Connect(new(28, 15), mimicRoom, new(1, 15), locked: false, backLocked: true);

        var (mimicRoomEast, _) = mimicRoom.Connect(new(28, 15), northPassage, new(1, 15), backLocked: false);
        var (mimicRoomSouth, _) = mimicRoom.Connect(new(14, 28), westCentre, new(14, 1), backLocked: false);
        mimicRoom.Spawn(
            Monster(140).At(21, 18),
            Monster(57).At(19, 14),
            Monster(140).At(16, 19),
            Monster(57).At(16, 11),
            Monster(140).At(14, 14),
            Monster(58).At(11, 17).Bonus(),
            Monster(58).At(7, 13));
        mimicRoom.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_PORTAL_OPENS_ONCE_ALL_DEFEATED))
            .OnCleared(r => r
                .OpenDoor(mimicRoomEast, mimicRoomSouth, mimicRoomWest)
                .Say(LanguageKey.TIMESPACE_EXIT_IS_OPEN));

        northPassage.Connect(new(28, 15), emptyPassage, new(1, 15), locked: false);
        northPassage.Connect(new(14, 28), centre, new(14, 1), locked: false);
        northPassage.Spawn(
            Monster(99).At(20, 18).Bonus(),
            Monster(13).At(20, 14),
            Monster(99).At(16, 11).Bonus(),
            Monster(141).At(11, 18),
            Monster(13).At(14, 12));

        var (_, northCornerWest) = emptyPassage.Connect(new(28, 15), northCorner, new(1, 15), locked: false, backLocked: true);
        var (_, bonusRoomNorth) = emptyPassage.Connect(new(14, 28), bonusRoom, new(14, 1), locked: false, backLocked: true);

        var (northCornerSouth, _) = northCorner.Connect(new(14, 28), eastPassage, new(14, 1), backLocked: false);
        northCorner.Spawn(
            Monster(58).At(18, 18),
            Monster(1).At(16, 15).Bonus(),
            Monster(58).At(15, 13).Bonus(),
            Monster(58).At(13, 16),
            Monster(136).At(12, 19).Bonus(),
            Monster(136).At(9, 13));
        northCorner.Spawn(Item(1042).At(20, 6));
        northCorner.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_PORTAL_OPENS_ONCE_ALL_DEFEATED))
            .OnCleared(r => r
                .OpenDoor(northCornerSouth, northCornerWest)
                .Say(LanguageKey.TIMESPACE_EXIT_IS_OPEN));

        eastPassage.Connect(new(14, 28), eastWing, new(14, 1), locked: false);
        eastPassage.Connect(new(1, 15), bonusRoom, new(28, 15), locked: false, backLocked: true);

        var (bonusRoomSouth, _) = bonusRoom.Connect(new(14, 28), crossing, new(14, 1), backLocked: false);
        bonusRoom.Connect(new(1, 15), centre, new(28, 15), backLocked: false);
        bonusRoom.Spawn(
            Monster(99).At(20, 16),
            Monster(66).At(17, 10),
            Monster(66).At(17, 18),
            Monster(20).At(16, 15),
            Monster(140).At(15, 10).Bonus(),
            Monster(136).At(13, 20).Bonus(),
            Monster(136).At(11, 13));
        bonusRoom.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_IN_TWO_MINUTES_FOR_BONUS)
                .StartRoomClock(TimeSpan.FromSeconds(120)))
            .OnCleared(r =>
            {
                r.OpenDoor(bonusRoomNorth, bonusRoomSouth);
                if (r.IsClockRunning)
                {
                    r.AddTime(TimeSpan.FromMinutes(3)).Say(LanguageKey.TIMESPACE_BONUS_THREE_MINUTES);
                }
            });

        crossing.Connect(new(28, 15), eastWing, new(1, 15), locked: false);
        crossing.Connect(new(14, 28), exitRoom, new(14, 1), locked: false);
        crossing.Connect(new(1, 15), southCentre, new(28, 15), locked: false);
        crossing.Spawn(
            Monster(99).At(17, 15),
            Monster(13).At(18, 16),
            Monster(99).At(17, 13),
            Monster(141).At(15, 20),
            Monster(13).At(13, 15).Bonus());

        southCentre.Connect(new(14, 1), centre, new(14, 28), locked: false);
        var (_, trapNorth) = southCentre.Connect(new(14, 28), trap, new(14, 1), locked: false, backLocked: true);
        southCentre.Portal(new(1, 15), demonRoom, new(28, 15), locked: false);
        southCentre.Spawn(
            Monster(99).At(17, 18),
            Monster(13).At(16, 15),
            Monster(99).At(16, 11).Bonus(),
            Monster(141).At(13, 19),
            Monster(13).At(13, 15).Bonus());

        var demonRoomDoors = new[]
        {
            demonRoom.Portal(new(14, 1), westCentre, new(14, 28)),
            demonRoom.Portal(new(28, 15), southCentre, new(1, 15)),
            demonRoom.Portal(new(14, 28), impRoom, new(14, 1)),
            demonRoom.Portal(new(1, 15), westWing, new(28, 15))
        };
        demonRoom.Spawn(
            Monster(66).At(20, 13),
            Monster(66).At(21, 17),
            Monster(66).At(14, 20).Bonus(),
            Monster(5).At(11, 14).Bonus());
        demonRoom.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_DEMONS_TO_OPEN_EXIT))
            .OnCleared(r => r
                .OpenDoor(demonRoomDoors)
                .Say(LanguageKey.TIMESPACE_EXITS_ALL_AROUND_OPEN));

        westWing.Portal(new(28, 15), demonRoom, new(1, 15), locked: false);
        var (_, leverRoomNorth) = westWing.Connect(new(14, 28), leverRoom, new(14, 1), locked: false, backLocked: true);
        westWing.Spawn(
            Monster(99).At(16, 14),
            Monster(13).At(18, 16),
            Monster(99).At(14, 12).Bonus(),
            Monster(141).At(13, 19),
            Monster(13).At(12, 14).Bonus());

        westCentre.Connect(new(28, 15), centre, new(1, 15), locked: false);
        westCentre.Portal(new(14, 28), demonRoom, new(14, 1), locked: false);
        westCentre.Spawn(
            Monster(100).At(19, 16),
            Monster(58).At(21, 10),
            Monster(12).At(18, 17),
            Monster(140).At(15, 18),
            Monster(140).At(11, 14),
            Monster(12).At(11, 16),
            Monster(58).At(11, 11).Bonus());

        centre.Spawn(
            Monster(13).At(23, 10).Bonus(),
            Monster(58).At(18, 12).Bonus(),
            Monster(99).At(18, 20),
            Monster(140).At(16, 11),
            Monster(65).At(15, 18).Bonus(),
            Monster(99).At(10, 13));

        var (_, huntRoomNorth) = eastWing.Connect(new(14, 28), huntRoom, new(15, 1), locked: false, backLocked: true);
        eastWing.Spawn(
            Monster(99).At(17, 16),
            Monster(13).At(19, 15),
            Monster(99).At(18, 10).Bonus(),
            Monster(141).At(12, 21),
            Monster(13).At(14, 16).Bonus());

        huntRoom.Connect(new(1, 15), exitRoom, new(28, 15), backLocked: false);
        huntRoom.Spawn(
            Monster(136).At(20, 17).Bonus(),
            Monster(136).At(18, 10),
            Monster(140).At(17, 19).Bonus(),
            Monster(136).At(12, 19),
            Monster(140).At(9, 12));
        huntRoom.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(huntRoomNorth)
                .AddTime(TimeSpan.FromSeconds(120))
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, trapEast) = exitRoom.Connect(new(1, 15), trap, new(29, 15), locked: false, backLocked: true);
        exitRoom.Exit(new(14, 28), locked: false);

        var (trapWest, _) = trap.Connect(new(1, 15), impRoom, new(29, 15), backLocked: false);
        trap.Spawn(
            Monster(57).At(18, 12),
            Monster(57).At(17, 17),
            Monster(57).At(13, 9).Bonus(),
            Monster(57).At(10, 16),
            Monster(271).At(13, 13));
        trap.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_DARK_TRAP_ONE_MINUTE)
                .StartRoomClock(TimeSpan.FromSeconds(60)))
            .OnClockOut(r => r
                .OpenDoor(trapNorth, trapEast, trapWest)
                .Say(LanguageKey.TIMESPACE_PORTAL_HAS_OPENED));

        impRoom.Portal(new(14, 1), demonRoom, new(14, 28), locked: false);
        var (_, leverRoomEast) = impRoom.Connect(new(1, 15), leverRoom, new(28, 15), locked: false, backLocked: true);

        leverRoom.Spawn(
            Monster(141).At(20, 16),
            Monster(136).At(19, 12),
            Monster(58).At(16, 9).Bonus(),
            Monster(136).At(11, 11),
            Monster(141).At(10, 17));
        leverRoom.OnEnter(r => r.Say(LanguageKey.TIMESPACE_SEE_LEVER_IN_CENTRE));
        leverRoom.Lever(new(15, 16))
            .OnUse(r => r.OpenDoor(leverRoomNorth, leverRoomEast));
    }
}

return new TimeSpace518();
