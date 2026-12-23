public class TimeSpace629 : TimeSpaceScript
{
    public TimeSpace629() : base(629, LanguageKey.TIMESPACE_629_TITLE)
    {
        Levels(47, 99);
        Start(8, 6);
        Requires(1012, 1);
        Lives(2);
        Clock(TimeSpan.FromSeconds(300));
        Objective(ObjectiveKind.UseObject, 1182, 2);

        var entrance = Room(4413, 5, 6);
        var corridor = Room(4410, 5, 5);
        var crossroads = Room(4400, 5, 4);
        var westRoom = Room(4411, 4, 4);
        var leverRoom = Room(4415, 5, 3);
        var eastRoom = Room(4406, 6, 4);
        var northEastRoom = Room(4412, 6, 3);

        entrance.Portal(new(12, 1), corridor, new(12, 23), locked: false);

        corridor.Portal(new(12, 1), crossroads, new(12, 23), locked: false);
        corridor.Portal(new(12, 23), entrance, new(12, 1), locked: false);

        crossroads.Portal(new(12, 1), leverRoom, new(12, 23), locked: false);
        crossroads.Portal(new(23, 12), eastRoom, new(1, 12), locked: false);
        crossroads.Portal(new(12, 23), corridor, new(12, 1), locked: false);
        crossroads.Portal(new(1, 12), westRoom, new(23, 11), locked: false);

        var westRoomToCrossroads = westRoom.Portal(new(23, 11), crossroads, new(1, 12));
        westRoom.Exit(new(1, 11), locked: false);
        var westSculpture = westRoom.Sculpture(new(5, 12), 1182, 1183);

        var leverRoomToCrossroads = leverRoom.Portal(new(12, 23), crossroads, new(12, 1));
        var lever = leverRoom.Lever(new(12, 12));

        var eastRoomToNorthEastRoom = eastRoom.Portal(new(12, 1), northEastRoom, new(11, 23));
        var eastRoomToCrossroads = eastRoom.Portal(new(1, 12), crossroads, new(23, 12));

        northEastRoom.Exit(new(11, 1), locked: false);
        var northEastRoomToEastRoom = northEastRoom.Portal(new(11, 23), eastRoom, new(12, 1));
        var northEastSculpture = northEastRoom.Sculpture(new(12, 5), 1182, 1183);

        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        westRoom.Spawn(
            Monster(150).At(19, 12),
            Monster(153).At(10, 12).Bonus(),
            Monster(153).At(10, 7),
            Monster(153).At(9, 17))
            .OnCleared(r => r
            .Unlock(westRoomToCrossroads)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));
        westSculpture.OnUse(r => r.Say(Game18NConstString.NewGoal));

        leverRoom.OnCleared(r => r
            .Unlock(leverRoomToCrossroads)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));
        lever.OnUse(r => r
            .Say(Game18NConstString.NewGoal)
            .Spawn(
            Monster(61).At(18, 13),
            Monster(61).At(17, 8),
            Monster(61).At(15, 14),
            Monster(61).At(13, 6),
            Monster(61).At(9, 14),
            Monster(61).At(9, 8),
            Monster(61).At(8, 10).Bonus()));

        eastRoom.Spawn(Monster(147).At(11, 12).Bonus().OnDeath(r => r.Spawn(
                    Monster(147).At(13, 8).OnDeath(r => r.Spawn(Monster(150).At(18, 12))),
                    Monster(147).At(13, 17))))
            .OnCleared(r => r
            .Unlock(eastRoomToNorthEastRoom)
            .Unlock(eastRoomToCrossroads)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));

        northEastRoom.Spawn(
            Monster(147).At(15, 8).Bonus(),
            Monster(150).At(12, 7).OnDeath(r => r.Spawn(
                    Monster(147).At(9, 10),
                    Monster(153).At(10, 5))))
            .OnCleared(r => r
            .Unlock(northEastRoomToEastRoom)
            .Say(Game18NConstString.ADoorHasOpened)
            .Say(Game18NConstString.QuickMissionComplete));
        northEastSculpture.OnUse(r => r.Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace629();
