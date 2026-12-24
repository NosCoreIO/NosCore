public class TimeSpace20 : TimeSpaceScript
{
    public TimeSpace20() : base(20, LanguageKey.TIMESPACE_20_TITLE)
    {
        Levels(30, 99);
        Start(11, 11);
        Requires(1012, 3);
        Lives(3);
        Clock(TimeSpan.FromSeconds(150));
        Objective(ObjectiveKind.UseObject, 1048, 4);
        Draw(2047, 3);
        Draw(2039, 3);
        Draw(235, 1);
        Special(1015, 2);
        Reward(2131, 2);
        Reward(1087, 1);
        Reputation(300);

        var room1 = Room(4201, 3, 11);
        var room2 = Room(4212, 3, 10);
        var room3 = Room(4200, 3, 9);
        var room4 = Room(4207, 2, 9);
        var room5 = Room(4206, 2, 8);
        var room6 = Room(4210, 4, 9);
        var room7 = Room(4212, 4, 8);
        var room8 = Room(4203, 4, 7);
        var room9 = Room(4209, 5, 8);
        var room10 = Room(4206, 3, 8);
        var room11 = Room(4203, 2, 7);
        var room12 = Room(4201, 5, 9);
        var room13 = Room(4203, 3, 7);
        var room14 = Room(5100, 4, 10);

        room1.Connect(new(14, 1), room2, new(14, 28), locked: false);
        room2.Connect(new(14, 1), room3, new(14, 28), locked: false);
        var (room2ToRoom14, _) = room2.Connect(new(28, 15), room14, new(1, 15));
        room3.Connect(new(14, 1), room10, new(14, 28), locked: false);
        room3.Connect(new(28, 15), room6, new(1, 15), locked: false);
        room3.Connect(new(1, 15), room4, new(28, 15), locked: false);
        room4.Connect(new(14, 1), room5, new(14, 28), locked: false);
        var (room5ToRoom11, room11ToRoom5) = room5.Connect(new(14, 1), room11, new(14, 28));
        room6.Connect(new(15, 1), room7, new(14, 28), locked: false);
        var (_, room8ToRoom7) = room7.Connect(new(14, 1), room8, new(14, 28), locked: false, backLocked: true);
        room7.Connect(new(28, 15), room9, new(1, 15), locked: false);
        var (room9ToRoom12, room12ToRoom9) = room9.Connect(new(14, 28), room12, new(14, 1));
        var (room10ToRoom13, room13ToRoom10) = room10.Connect(new(14, 1), room13, new(14, 28));
        var room14Exit = room14.Exit(new(28, 14));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.Say(Game18NConstString.NewGoal).Dialog(6104));

        room3.OnEnter(r => r.Say(LanguageKey.TIMESPACE_LITTLE_TIME_LEFT));

        room5.Spawn(
            Monster(141).At(18, 16).OnDeath(r => r.Spawn(Monster(100).At(23, 16))),
            Monster(100).At(13, 11),
            Monster(100).At(11, 13).OnDeath(r => r.Spawn(Monster(141).At(12, 18))));
        room5.OnEnter(r => r
                .Say(LanguageKey.TIMESPACE_SECOND_PLACE_TO_VISIT)
                .OpenDoor(room5ToRoom11));

        room7.OnEnter(r => r.Say(LanguageKey.TIMESPACE_TOP_DOOR_OPENED));

        room8.Spawn(
            Monster(100).At(22, 17).OnDeath(r => r
                .Spawn(Monster(100).At(9, 14).OnDeath(r => r.Spawn(Monster(141).At(7, 18))))),
            Monster(100).At(22, 10).Bonus().OnDeath(r => r
                .Spawn(
                    Monster(141).At(14, 18).OnDeath(r => r
                        .Spawn(
                            Monster(141).At(24, 18).OnDeath(r => r
                                .Spawn(Monster(141).At(17, 18).OnDeath(r => r.Spawn(Monster(65).At(16, 12).Bonus())))))))));
        room8.Sculpture(new(17, 15), 1048, 1049).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Say(Game18NConstString.NewGoal));
        room8.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(room8ToRoom7)
                .AddTime(TimeSpan.FromSeconds(100))
                .Dialog(6105));

        room9.OnEnter(r => r.Say(LanguageKey.TIMESPACE_THIRD_PLACE_TO_VISIT));

        room10.Spawn(
            Monster(141).At(20, 16).OnDeath(r => r.Spawn(Monster(141).At(24, 16))),
            Monster(141).At(16, 13).OnDeath(r => r.Spawn(Monster(141).At(12, 20))),
            Monster(141).At(10, 12));
        room10.OnEnter(r => r.Say(LanguageKey.TIMESPACE_FOURTH_PLACE_TO_VISIT));

        room11.Spawn(
            Monster(100).At(5, 16),
            Monster(100).At(6, 16).OnDeath(r => r
                .Spawn(
                    Monster(100).At(8, 11).OnDeath(r => r
                        .Spawn(
                            Monster(141).At(19, 17).OnDeath(r => r
                                .Spawn(
                                    Monster(100).At(20, 11).OnDeath(r => r.Spawn(Monster(65).At(11, 18))),
                                    Monster(100).At(23, 13))))),
                    Monster(141).At(11, 14).OnDeath(r => r
                        .Spawn(Monster(141).At(16, 13).OnDeath(r => r.Spawn(Monster(100).At(22, 17))))))));
        room11.Sculpture(new(15, 17), 1048, 1049).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Say(Game18NConstString.NewGoal));
        room11.OnCleared(r => r
                .OpenDoor(room11ToRoom5)
                .AddTime(TimeSpan.FromSeconds(100))
                .Dialog(6106)
                .Unlock(room9ToRoom12));

        room12.Spawn(
            Monster(58).At(19, 13),
            Monster(58).At(18, 20),
            Monster(58).At(15, 19),
            Monster(58).At(14, 11).Bonus(),
            Monster(58).At(11, 19).OnDeath(r => r.Spawn(Monster(65).At(7, 15), Monster(65).At(12, 16))),
            Monster(58).At(9, 11));
        room12.Sculpture(new(16, 15), 1048, 1049).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Say(Game18NConstString.NewGoal)
            .Unlock(room10ToRoom13));
        room12.OnCleared(r => r
                .OpenDoor(room12ToRoom9)
                .AddTime(TimeSpan.FromSeconds(100))
                .Dialog(6107));

        room13.Spawn(
            Monster(56).At(21, 16),
            Monster(56).At(15, 19).OnDeath(r => r
                .Spawn(
                    Monster(56).At(22, 13).OnDeath(r => r
                        .Spawn(
                            Monster(65).At(6, 16),
                            Monster(56).At(9, 19).OnDeath(r => r.Spawn(Monster(65).At(23, 18))))))),
            Monster(56).At(10, 10).Bonus().OnDeath(r => r.Spawn(Monster(56).At(4, 15))),
            Monster(56).At(9, 13));
        room13.Sculpture(new(14, 17), 1048, 1049).OnUse(r => r
            .Say(Game18NConstString.ObjectHasBeenMoved)
            .Say(Game18NConstString.NewGoal)
            .Unlock(room2ToRoom14));
        room13.OnCleared(r => r
                .OpenDoor(room13ToRoom10)
                .AddTime(TimeSpan.FromSeconds(100))
                .Dialog(6109));

        room14.Spawn(
            Monster(58).At(23, 16),
            Monster(58).At(20, 9),
            Monster(58).At(21, 20),
            Monster(58).At(19, 9),
            Monster(58).At(16, 22),
            Monster(58).At(13, 22).Bonus(),
            Monster(58).At(13, 9).Bonus().OnDeath(r => r
                .Spawn(
                    Monster(141).At(8, 13),
                    Monster(141).At(10, 7),
                    Monster(141).At(10, 20).OnDeath(r => r.Spawn(Monster(59).At(17, 14).Bonus())))));
        room14.Spawn(
            Npc(320).At(18, 17).Escort(),
            Npc(320).At(15, 11).Escort(),
            Npc(320).At(16, 18).Escort(),
            Npc(320).At(12, 16).Escort(),
            Npc(320).At(12, 12).Escort());
        room14.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES))
            .OnCleared(r => r.OpenDoor(room14Exit).Dialog(6110));
    }
}

return new TimeSpace20();
