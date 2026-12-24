public class TimeSpace28 : TimeSpaceScript
{
    public TimeSpace28() : base(28, LanguageKey.TIMESPACE_28_TITLE)
    {
        Levels(38, 99);
        Start(11, 11);
        Requires(1012, 3);
        Lives(1);
        Clock(TimeSpan.FromSeconds(100));
        Objective(ObjectiveKind.Conversation, 6130, 1);
        Draw(711, 1);
        Draw(1027, 10);
        Special(1011, 50);
        Reward(2133, 1);
        Reward(1087, 1);
        Reputation(380);

        var room1 = Room(4202, 0, 7);
        var room2 = Room(4209, 1, 7);
        var room3 = Room(4207, 1, 8);
        var room4 = Room(4209, 2, 8);
        var room5 = Room(4206, 2, 9);
        var room6 = Room(4207, 2, 10);
        var room7 = Room(4210, 3, 10);
        var room8 = Room(4203, 3, 9);

        room1.Connect(new(28, 15), room2, new(1, 15), locked: false);
        room2.Connect(new(14, 28), room3, new(14, 1), locked: false, backLocked: true);
        var (room3ToRoom4, _) = room3.Connect(new(28, 15), room4, new(1, 15));
        var (room4ToRoom5, _) = room4.Connect(new(14, 28), room5, new(14, 1));
        var (room5ToRoom6, _) = room5.Connect(new(14, 28), room6, new(14, 1));
        var (room6ToRoom7, _) = room6.Connect(new(28, 15), room7, new(1, 15));
        var (room7ToRoom8, _) = room7.Connect(new(15, 1), room8, new(14, 28), backLocked: false);
        room8.Exit(new(15, 4), locked: false);

        room1.OnEnter(r => r
                .SayToRoom(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.SayToRoom(Game18NConstString.NewGoal).Dialog(6129));

        room3.Spawn(
            Monster(145).At(20, 16).OnDeath(r => r
                .Spawn(
                    Monster(59).At(6, 13),
                    Monster(59).At(7, 18),
                    Monster(59).At(9, 14),
                    Monster(59).At(10, 7),
                    Monster(59).At(10, 12),
                    Monster(59).At(10, 16),
                    Monster(59).At(10, 21).Bonus(),
                    Monster(59).At(12, 19),
                    Monster(59).At(13, 10),
                    Monster(59).At(13, 13),
                    Monster(59).At(15, 19))));
        room3.Lever(new(16, 15)).OnUse(r => r
            .Unlock(room3ToRoom4)
            .AddTime(TimeSpan.FromSeconds(30))
            .SayToRoom(Game18NConstString.ADoorHasOpened)
            .SayToRoom(Game18NConstString.NewGoal));

        room4.Spawn(
            Monster(145).At(13, 14).Bonus().OnDeath(r => r
                .Spawn(
                    Monster(137).At(4, 15),
                    Monster(137).At(6, 10),
                    Monster(137).At(7, 20),
                    Monster(137).At(8, 15),
                    Monster(137).At(9, 8),
                    Monster(137).At(10, 14),
                    Monster(137).At(10, 21),
                    Monster(137).At(11, 9),
                    Monster(137).At(13, 19),
                    Monster(137).At(14, 12),
                    Monster(137).At(14, 23).Bonus(),
                    Monster(137).At(15, 6),
                    Monster(137).At(15, 9),
                    Monster(137).At(16, 19),
                    Monster(137).At(17, 9))));
        room4.Lever(new(15, 15)).OnUse(r => r
            .Unlock(room4ToRoom5)
            .AddTime(TimeSpan.FromSeconds(30))
            .SayToRoom(Game18NConstString.ADoorHasOpened)
            .SayToRoom(Game18NConstString.NewGoal));

        room5.Spawn(
            Monster(145).At(17, 16).OnDeath(r => r
                .Spawn(
                    Monster(23).At(10, 10),
                    Monster(23).At(10, 12),
                    Monster(23).At(10, 15),
                    Monster(23).At(10, 18),
                    Monster(23).At(10, 22),
                    Monster(23).At(11, 10),
                    Monster(23).At(12, 22),
                    Monster(23).At(14, 10),
                    Monster(23).At(15, 22),
                    Monster(23).At(17, 10),
                    Monster(23).At(18, 22),
                    Monster(23).At(19, 22))),
            Monster(145).At(13, 14).Bonus());
        room5.Lever(new(12, 15)).OnUse(r => r
            .Unlock(room5ToRoom6)
            .AddTime(TimeSpan.FromSeconds(30))
            .SayToRoom(Game18NConstString.ADoorHasOpened)
            .SayToRoom(Game18NConstString.NewGoal));

        room6.Spawn(
            Monster(145).At(17, 15),
            Monster(145).At(15, 12),
            Monster(145).At(12, 15).Bonus().OnDeath(r => r
                .Spawn(
                    Monster(137).At(5, 10),
                    Monster(137).At(5, 16),
                    Monster(137).At(8, 13),
                    Monster(137).At(8, 16),
                    Monster(137).At(8, 18),
                    Monster(137).At(8, 23),
                    Monster(137).At(9, 8),
                    Monster(137).At(10, 10),
                    Monster(137).At(11, 20),
                    Monster(137).At(13, 6),
                    Monster(137).At(13, 12).Bonus(),
                    Monster(137).At(13, 17),
                    Monster(137).At(14, 9),
                    Monster(137).At(14, 21),
                    Monster(137).At(14, 24),
                    Monster(137).At(16, 7))));
        room6.Lever(new(15, 16)).OnUse(r => r
            .Unlock(room6ToRoom7)
            .AddTime(TimeSpan.FromSeconds(30))
            .SayToRoom(Game18NConstString.ADoorHasOpened)
            .SayToRoom(Game18NConstString.NewGoal));

        room7.Spawn(
            Monster(145).At(18, 18).Bonus(),
            Monster(145).At(19, 13),
            Monster(145).At(11, 18).OnDeath(r => r
                .Spawn(
                    Monster(67).At(8, 11),
                    Monster(67).At(8, 13),
                    Monster(67).At(8, 17),
                    Monster(67).At(9, 20),
                    Monster(67).At(11, 8),
                    Monster(67).At(13, 13),
                    Monster(67).At(13, 17),
                    Monster(67).At(14, 8),
                    Monster(67).At(16, 22),
                    Monster(67).At(17, 13),
                    Monster(67).At(18, 16))),
            Monster(145).At(10, 12));
        room7.Lever(new(16, 16)).OnUse(r => r
            .Unlock(room7ToRoom8)
            .SayToRoom(Game18NConstString.ADoorHasOpened)
            .SayToRoom(Game18NConstString.NewGoal));

        room8.OnEnter(r => r.SayToRoom(Game18NConstString.NewGoal).Dialog(6130));
    }
}

return new TimeSpace28();
