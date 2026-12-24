public class TimeSpace11 : TimeSpaceScript
{
    public TimeSpace11() : base(11, LanguageKey.TIMESPACE_11_TITLE)
    {
        Levels(21, 99);
        Start(9, 11);
        Requires(1012, 2);
        Lives(1);
        Clock(TimeSpan.FromSeconds(500));
        Draw(156, 1);
        Draw(158, 1);
        Draw(160, 1);
        Special(1018, 3);
        Reward(1027, 1);
        Reward(1087, 1);
        Reputation(210);

        var room1 = Room(5206, 2, 8);
        var room2 = Room(5206, 2, 9);
        var room3 = Room(5201, 2, 10);
        var room4 = Room(5204, 3, 10);

        room1.Connect(new(12, 23), room2, new(12, 1), locked: false);
        var (_, room3ToRoom2) = room2.Connect(new(12, 23), room3, new(25, 1), locked: false, backLocked: true);
        var (room3ToRoom4, _) = room3.Connect(new(48, 25), room4, new(1, 12));
        var room4Exit = room4.Exit(new(23, 12));

        var room3Wave = new[]
        {
            Monster(108).At(18, 21),
            Monster(105).At(18, 24),
            Monster(108).At(19, 21),
            Monster(105).At(21, 21),
            Monster(106).At(22, 18),
            Monster(105).At(22, 24),
            Monster(105).At(23, 21),
        };

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Spawn(
            Npc(322).At(16, 9),
            Npc(320).At(10, 4),
            Npc(322).At(14, 18),
            Npc(320).At(14, 16),
            Npc(337).At(14, 12),
            Npc(320).At(10, 16),
            Npc(322).At(9, 18));
        room2.OnEnter(r => r.Dialog(6062));

        room3.Spawn(
            Monster(18).At(28, 28),
            Monster(18).At(26, 28),
            Monster(18).At(24, 28),
            Monster(18).At(22, 28),
            Monster(18).At(19, 18),
            Monster(18).At(17, 18));
        room3.Spawn(
            Npc(320).At(31, 37),
            Npc(320).At(28, 37),
            Npc(320).At(27, 47),
            Npc(320).At(26, 47),
            Npc(320).At(26, 37),
            Npc(320).At(25, 47),
            Npc(320).At(22, 46),
            Npc(320).At(23, 40),
            Npc(320).At(23, 37),
            Npc(320).At(22, 47),
            Npc(320).At(21, 47),
            Npc(320).At(20, 37),
            Npc(320).At(19, 47),
            Npc(320).At(18, 37));
        room3.OnEnter(r => r
                .StartRoomClock(TimeSpan.FromSeconds(300))
                .Say(Game18NConstString.EnemiesReinforcements)
                .Objective(LanguageKey.TIMESPACE_GOAL_HOLD_OFF_MINERS)
                .Spawn(room3Wave)
                .After(TimeSpan.FromSeconds(30), r => r.Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(60), r => r.Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(90), r => r.Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(120), r => r.Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(150), r => r.Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(180), r => r.Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(210), r => r.Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(240), r => r.Spawn(room3Wave))
                .After(TimeSpan.FromSeconds(270), r => r.Spawn(room3Wave)))
            .OnClockOut(r => r
                .Dismiss(18, 105, 106, 108)
                .OpenDoor(room3ToRoom4, room3ToRoom2)
                .Dialog(6064));

        room4.Spawn(Npc(320).At(8, 13), Npc(320).At(8, 10));
        room4.OnEnter(r => r.Dialog(6065))
            .OnDialogClosed(6065, r => r
                .Spawn(
                    Monster(109).At(20, 14),
                    Monster(109).At(20, 12),
                    Monster(109).At(20, 9))
                .Objective())
            .OnCleared(r => r.OpenDoor(room4Exit).Dialog(6066));
    }
}

return new TimeSpace11();
