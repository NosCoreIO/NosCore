public class TimeSpace50 : TimeSpaceScript
{
    public TimeSpace50() : base(50, LanguageKey.TIMESPACE_50_TITLE)
    {
        Levels(58, 99);
        Start(8, 14);
        Requires(1012, 5);
        Lives(2);
        Clock(TimeSpan.FromSeconds(820));
        Draw(535, 1);
        Special(1013, 30);
        Reward(2131, 4);
        Reward(1087, 1);
        Reputation(580);

        var entrance = Room(4814, 0, 8);
        var path = Room(4805, 1, 8);
        var firstHunt = Room(2101, 2, 8);
        var way = Room(4805, 3, 8);
        var spiderHunt = Room(2101, 4, 8);

        entrance.Connect(new(29, 14), path, new(1, 14), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        var (_, firstHuntBack) = path.Connect(new(28, 14), firstHunt, new(5, 20), locked: false, backLocked: true);
        path.OnEnter(r => r.Say(LanguageKey.TIMESPACE_HUNT_MAY_NOT_BE_EASY));

        var (firstHuntOut, _) = firstHunt.Connect(new(35, 20), way, new(1, 14), backLocked: false);
        firstHunt.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(720)))
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 134, 2), times: 5)
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 88, 2), from: TimeSpan.FromSeconds(60), times: 5)
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 154, 2), from: TimeSpan.FromSeconds(120), times: 5)
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 232, 2), from: TimeSpan.FromSeconds(180), times: 5)
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 200, 1), from: TimeSpan.FromSeconds(240), times: 5)
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 235, 1), from: TimeSpan.FromSeconds(300), times: 5)
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 204, 2), from: TimeSpan.FromSeconds(360), times: 3)
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 206, 3), from: TimeSpan.FromSeconds(420), times: 3)
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 218, 1), from: TimeSpan.FromSeconds(480), times: 3)
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 202, 3), from: TimeSpan.FromSeconds(540), times: 3)
            .OnClockOut(r => r
                .OpenDoor(firstHuntBack, firstHuntOut)
                .Say(LanguageKey.TIMESPACE_MONSTER_HUNTING_GROUND)
                .Dismiss()
                .Say(LanguageKey.TIMESPACE_MONSTERS_DISAPPEAR)
                .AddTime(TimeSpan.FromSeconds(700)));

        var (_, spiderHuntBack) = way.Connect(new(28, 14), spiderHunt, new(5, 20), locked: false, backLocked: true);

        var exit = spiderHunt.Exit(new(35, 20));
        spiderHunt.Spawn(Monster(220).At(20, 20));
        spiderHunt.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(600)))
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 217, 4), times: 15)
            .Every(TimeSpan.FromSeconds(30), r => Reinforce(r, 214, 2), from: TimeSpan.FromSeconds(360), times: 7)
            .OnClockOut(r => r
                .OpenDoor(exit)
                .OpenDoor(spiderHuntBack)
                .Dismiss()
                .Say(LanguageKey.TIMESPACE_SPIDER_KING_VANISHED));
    }

    private static void Reinforce(RoomEvent room, short vNum, short count) => room
        .Spawn(Monster(vNum).Anywhere().Count(count))
        .Say(Game18NConstString.EnemiesReinforcements);
}

return new TimeSpace50();
