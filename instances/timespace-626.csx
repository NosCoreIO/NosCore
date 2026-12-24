public class TimeSpace626 : TimeSpaceScript
{
    public TimeSpace626() : base(626, LanguageKey.TIMESPACE_626_TITLE)
    {
        Levels(30, 99);
        Start(11, 11);
        Lives(1);
        Objective(ObjectiveKind.KillMonster, 355, 1);

        var room1 = Room(4201, 3, 11);
        var room2 = Room(4206, 3, 10);
        var room3 = Room(4203, 3, 9);

        var (_, room2ToRoom1) = room1.Connect(new(14, 1), room2, new(14, 28), locked: false, backLocked: true);
        var (room2ToRoom3, _) = room2.Connect(new(14, 1), room3, new(14, 28));

        var room2Wave1 = new[]
        {
            Monster(381).At(11, 14),
            Monster(381).At(11, 14),
        };

        var room2Wave2 = new[]
        {
            Monster(381).At(11, 14),
            Monster(381).At(11, 14),
            Monster(381).At(15, 10),
        };

        var room2Wave3 = new[]
        {
            Monster(381).At(15, 10),
            Monster(381).At(19, 14),
            Monster(381).At(19, 14),
            Monster(381).At(19, 14),
        };

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Spawn(Monster(381).At(18, 8), Monster(381).At(10, 8));
        room2.OnEnter(r => r
                .StartClock(TimeSpan.FromSeconds(300))
                .StartRoomClock(TimeSpan.FromSeconds(190))
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(room2Wave1)
                .After(TimeSpan.FromSeconds(30), r => r.Spawn(room2Wave1))
                .After(TimeSpan.FromSeconds(60), r => r.Spawn(room2Wave2))
                .After(TimeSpan.FromSeconds(90), r => r.Spawn(room2Wave2))
                .After(TimeSpan.FromSeconds(120), r => r
                    .Spawn(
                        Monster(381).At(11, 14),
                        Monster(381).At(11, 14),
                        Monster(381).At(15, 10),
                        Monster(381).At(19, 14),
                        Monster(381).At(19, 14),
                        Monster(381).At(19, 14)))
                .After(TimeSpan.FromSeconds(150), r => r.Spawn(room2Wave3))
                .After(TimeSpan.FromSeconds(180), r => r.Spawn(room2Wave3)))
            .OnClockOut(r => r
                .Dismiss(381)
                .OpenDoor(room2ToRoom3, room2ToRoom1)
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(Game18NConstString.NewGoal));

        room3.Spawn(
            Monster(381).At(21, 12).Bonus(),
            Monster(381).At(18, 12).Bonus(),
            Monster(381).At(12, 12),
            Monster(381).At(9, 12).Bonus());
        room3.OnKills(4, r => r.Spawn(Monster(355).At(15, 9).Bonus()));
        room3.OnCleared(r => r
                .Say(Game18NConstString.QuickMissionComplete)
                .Say(Game18NConstString.NewGoal)
                .Say(Game18NConstString.QuestComplete)
                .Succeed());
    }
}

return new TimeSpace626();
