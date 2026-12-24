public class TimeSpace21 : TimeSpaceScript
{
    public TimeSpace21() : base(21, LanguageKey.TIMESPACE_21_TITLE)
    {
        Levels(31, 99);
        Start(8, 14);
        Requires(1012, 3);
        Lives(1);
        Clock(TimeSpan.FromSeconds(200));
        Objective(ObjectiveKind.KillMonster, 318, 1);
        Draw(98, 1);
        Draw(111, 1);
        Draw(124, 1);
        Special(224, 1);
        Reward(2131, 1);
        Reward(1087, 1);
        Reputation(310);

        var room1 = Room(5100, 3, 11);
        var room2 = Room(5100, 3, 10);
        var room3 = Room(5100, 3, 9);
        var room4 = Room(5100, 3, 8);
        var room5 = Room(5100, 3, 7);
        var room6 = Room(5100, 3, 6);

        room1.Connect(new(14, 1), room2, new(14, 28), locked: false);
        room2.Connect(new(14, 1), room3, new(14, 28), locked: false);
        var (room3ToRoom4, _) = room3.Connect(new(14, 1), room4, new(14, 28), backLocked: false);
        var (room4ToRoom5, _) = room4.Connect(new(14, 1), room5, new(14, 28), backLocked: false);
        var (room5ToRoom6, _) = room5.Connect(new(14, 1), room6, new(14, 28));
        room6.Exit(new(14, 1), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.Say(Game18NConstString.NewGoal).Dialog(6111));

        room3.Spawn(
            Monster(20).At(20, 22),
            Monster(20).At(20, 13).Bonus(),
            Monster(20).At(20, 6).Bonus(),
            Monster(140).At(15, 8),
            Monster(140).At(15, 17),
            Monster(140).At(15, 10),
            Monster(140).At(12, 16),
            Monster(20).At(9, 21),
            Monster(20).At(9, 14),
            Monster(20).At(9, 6));
        room3.Lever(new(11, 12)).OnUse(r => r.OpenDoor(room3ToRoom4).Say(Game18NConstString.NewGoal));

        room4.Spawn(
            Monster(141).At(22, 17),
            Monster(20).At(22, 14),
            Monster(20).At(20, 10).Bonus(),
            Monster(141).At(18, 14),
            Monster(20).At(17, 6),
            Monster(20).At(13, 5),
            Monster(141).At(12, 12).Bonus(),
            Monster(20).At(10, 7),
            Monster(141).At(9, 16),
            Monster(20).At(7, 10),
            Monster(20).At(6, 13));
        room4.Lever(new(11, 14)).OnUse(r => r.OpenDoor(room4ToRoom5).Say(Game18NConstString.NewGoal));

        room5.Spawn(
            Monster(20).At(24, 17),
            Monster(20).At(19, 11),
            Monster(20).At(16, 6),
            Monster(20).At(13, 6).Bonus(),
            Monster(20).At(9, 11),
            Monster(20).At(5, 17));
        room5.Lever(new(14, 9)).OnUse(r => r.OpenDoor(room5ToRoom6).Say(Game18NConstString.NewGoal));

        room6.OnEnter(r => r.Dialog(6112))
            .OnDialogClosed(6112, r => r
                .Spawn(
                    Monster(4).At(18, 13),
                    Monster(4).At(14, 10),
                    Monster(4).At(10, 13),
                    Monster(318).At(14, 8).Bonus()))
            .OnCleared(r => r.Say(Game18NConstString.NewGoal).Dialog(6113));
    }
}

return new TimeSpace21();
