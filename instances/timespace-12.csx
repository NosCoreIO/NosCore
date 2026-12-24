public class TimeSpace12 : TimeSpaceScript
{
    public TimeSpace12() : base(12, LanguageKey.TIMESPACE_12_TITLE)
    {
        Levels(22, 99);
        MonsterLevel(337, 22);
        Start(11, 11);
        Requires(1012, 2);
        Lives(2);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(250));
        Draw(2034, 2);
        Draw(2042, 2);
        Draw(2046, 2);
        Draw(2038, 2);
        Special(1027, 30);
        Reward(1027, 1);
        Reward(1087, 1);
        Reputation(220);

        var room1 = Room(4100, 2, 8);
        var room2 = Room(4102, 2, 9);
        var room3 = Room(2101, 3, 9);
        var room4 = Room(4112, 4, 9);

        room1.Connect(new(14, 28), room2, new(14, 1), locked: false);
        room2.Connect(new(28, 14), room3, new(5, 20), locked: false, backLocked: true);
        var (room3ToRoom4, _) = room3.Connect(new(35, 20), room4, new(1, 15), backLocked: false);
        room4.Exit(new(28, 14), locked: false);

        var room3Wave = new[]
        {
            Monster(131).At(30, 22),
            Monster(56).At(30, 25),
            Monster(57).At(30, 26),
            Monster(136).At(30, 28),
            Monster(131).At(30, 33),
        };

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.Dialog(6067));

        room3.Spawn(
            Monster(19).At(33, 19),
            Monster(19).At(33, 18),
            Monster(19).At(33, 17),
            Monster(19).At(33, 15),
            Monster(19).At(33, 13),
            Monster(19).At(33, 11));
        room3.Spawn(
            Npc(320).At(10, 25),
            Npc(322).At(10, 22),
            Npc(322).At(9, 20),
            Npc(320).At(9, 20),
            Npc(322).At(12, 17),
            Npc(322).At(10, 15),
            Npc(337).At(10, 14).Protected().Escort(),
            Npc(320).At(10, 11),
            Npc(322).At(8, 23),
            Npc(322).At(8, 19));
        room3.OnEnter(r => r
                .StartRoomClock(TimeSpan.FromSeconds(180))
                .Say(Game18NConstString.EnemiesReinforcements)
                .Objective(LanguageKey.TIMESPACE_GOAL_PROTECT_CAPTAIN)
                .Spawn(room3Wave)
                .After(TimeSpan.FromSeconds(30), r => r.Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(60), r => r
                    .Spawn(
                        Monster(131).At(30, 15),
                        Monster(56).At(30, 20),
                        Monster(131).At(30, 22),
                        Monster(56).At(30, 25),
                        Monster(57).At(30, 26),
                        Monster(136).At(30, 28),
                        Monster(57).At(30, 30),
                        Monster(131).At(30, 33)))
                .After(TimeSpan.FromSeconds(90), r => r
                    .Spawn(
                        Monster(131).At(30, 15),
                        Monster(56).At(30, 20),
                        Monster(56).At(30, 25),
                        Monster(57).At(30, 30),
                        Monster(131).At(30, 33)))
                .After(TimeSpan.FromSeconds(120), r => r
                    .Spawn(
                        Monster(136).At(30, 10),
                        Monster(131).At(30, 15),
                        Monster(56).At(30, 20),
                        Monster(56).At(30, 25),
                        Monster(57).At(30, 30),
                        Monster(131).At(30, 33)))
                .After(TimeSpan.FromSeconds(150), r => r
                    .Spawn(
                        Monster(136).At(30, 10),
                        Monster(56).At(30, 25),
                        Monster(57).At(30, 30))))
            .OnClockOut(r => r
                .Dismiss(19, 56, 57, 131, 136)
                .OpenDoor(room3ToRoom4)
                .Dialog(6068));

        room4.OnEnter(r => r.Dialog(6069));
    }
}

return new TimeSpace12();
