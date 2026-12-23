public class TimeSpace61 : TimeSpaceScript
{
    public TimeSpace61() : base(61, LanguageKey.TIMESPACE_61_TITLE)
    {
        Levels(65, 99);
        Start(11, 13);
        Requires(1012, 6);
        Lives(2);
        Clock(TimeSpan.FromSeconds(420));
        Special(2048, 30);
        Reward(2099, 4);
        Reward(1087, 1);
        Reputation(650);

        var entrance = Room(4800, 0, 6);
        var path = Room(4800, 1, 6);
        var firstHunt = Room(2101, 2, 6);
        var secondHunt = Room(2101, 2, 7);
        var way = Room(4800, 1, 7);

        entrance.Connect(new(28, 14), path, new(1, 14), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        var (_, firstHuntBack) = path.Connect(new(28, 14), firstHunt, new(5, 20), locked: false, backLocked: true);

        var (firstHuntOut, secondHuntBack) = firstHunt.Connect(new(20, 35), secondHunt, new(20, 5));
        firstHunt.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(300)))
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(
                    Monster(205).Anywhere(),
                    Monster(237).Anywhere(),
                    Monster(243).Anywhere(),
                    Monster(246).Anywhere())
                .Say(Game18NConstString.EnemiesReinforcements))
            .OnClockOut(r => r
                .Dismiss(205, 237, 243, 246)
                .OpenDoor(firstHuntBack, firstHuntOut)
                .AddTime(TimeSpan.FromSeconds(400))
                .Say(LanguageKey.TIMESPACE_MONSTERS_GONE_EXIT_OPENED));

        var (secondHuntOut, _) = secondHunt.Connect(new(5, 20), way, new(28, 14), backLocked: false);
        secondHunt.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(300)))
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(235).Anywhere().Count(10))
                .Say(Game18NConstString.EnemiesReinforcements), times: 9)
            .OnClockOut(r => r
                .Dismiss(235)
                .OpenDoor(secondHuntBack, secondHuntOut)
                .Say(LanguageKey.TIMESPACE_MONSTERS_GONE_EXIT_OPENED));

        way.Exit(new(15, 28), locked: false);
    }
}

return new TimeSpace61();
