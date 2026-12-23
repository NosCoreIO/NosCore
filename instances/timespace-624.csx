public class TimeSpace624 : TimeSpaceScript
{
    public TimeSpace624() : base(624, LanguageKey.TIMESPACE_624_TITLE)
    {
        Levels(30, 99);
        Start(11, 11);
        Lives(2);
        KillAllMonsters();

        var room1 = Room(4201, 4, 11);
        var room2 = Room(4206, 4, 10);
        var room3 = Room(4206, 4, 9);
        var room4 = Room(4206, 4, 8);

        room1.Connect(new(14, 1), room2, new(14, 28), locked: false, backLocked: true);
        var (room2ToRoom3, _) = room2.Connect(new(14, 1), room3, new(14, 28));
        var (room3ToRoom4, _) = room3.Connect(new(14, 1), room4, new(14, 28));
        var room4Exit = room4.Exit(new(14, 1));

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.Spawn(
            Monster(196).At(20, 13).Bonus().OnDeath(r => r
                .Spawn(Monster(196).At(12, 13), Monster(196).At(21, 13).Bonus())),
            Monster(196).At(11, 11).Bonus());
        room2.OnEnter(r => r.StartClock(TimeSpan.FromSeconds(200)))
            .OnCleared(r => r
                .OpenDoor(room2ToRoom3)
                .Say(Game18NConstString.QuickMissionComplete));

        room3.Spawn(
            Monster(196).At(9, 10).Bonus().OnDeath(r => r
                .Spawn(
                    Monster(196).At(10, 16),
                    Monster(196).At(15, 10).OnDeath(r => r
                        .Spawn(
                            Monster(196).At(20, 16),
                            Monster(196).At(21, 10).Bonus(),
                            Monster(196).At(21, 12))))),
            Monster(196).At(8, 12));
        room3.OnCleared(r => r
                .OpenDoor(room3ToRoom4)
                .AddTime(TimeSpan.FromSeconds(80))
                .Say(Game18NConstString.QuickMissionComplete));

        room4.Spawn(
            Monster(196).At(18, 18).OnDeath(r => r
                .Spawn(
                    Monster(196).At(20, 12).Bonus().OnDeath(r => r
                        .Spawn(
                            Monster(196).At(6, 15).Bonus().OnDeath(r => r
                                .Spawn(
                                    Monster(196).At(11, 9),
                                    Monster(196).At(15, 9).Bonus(),
                                    Monster(196).At(19, 9))),
                            Monster(196).At(9, 11).Bonus())),
                    Monster(196).At(23, 15))),
            Monster(196).At(12, 18).Bonus());
        room4.OnCleared(r => r
                .OpenDoor(room4Exit)
                .Say(Game18NConstString.QuickMissionComplete)
                .CompleteKillAll()
                .Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace624();
