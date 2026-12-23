// Four of the 19 rooms are unknown, and so is part of room (5, 5):
// - Rooms (3, 3), (5, 3), (6, 3) and (7, 3) were never entered: their maps, monsters and events are
//   not known, so they and the locked doors leading to them, from (3, 4) at (22, 4), (5, 4) at (21, 4),
//   (6, 4) at (20, 4) and (7, 4) at (22, 4), are left out.
// - Room (5, 5) held five sealed keys (1057) at (11, 7), (14, 12), (32, 22), (11, 15) and (18, 14).
//   Taking the one at (14, 12) took the others away, said a door opened somewhere, opened the room's
//   door to (5, 4) and asked to find a key; the door from (4, 4) to the exit room was open from then on.
//   What the other keys do, and whether the right key or its cell change from run to run, is not known:
//   the script lays one key on a cell picked for each run.
public class TimeSpace72 : TimeSpaceScript
{
    public TimeSpace72() : base(72, LanguageKey.TIMESPACE_72_TITLE)
    {
        Levels(74, 99);
        Start(21, 17);
        Requires(1012, 8);
        Lives(1);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(1500));
        Draw(1012, 5);
        Draw(1013, 3);
        Draw(2231, 2);
        GoldPerKill(251.6m);
        Reputation(740);

        var entrance = Room(4641, 4, 6);
        var firstTalk = Room(4646, 5, 6);
        var secondTalk = Room(4647, 5, 7);
        var thirdTalk = Room(4641, 4, 7);
        var troupe = Room(4644, 3, 7);
        var firstBattle = Room(4642, 3, 6);
        var secondBattle = Room(4645, 3, 5);
        var thirdBattle = Room(4641, 4, 5);
        var keyRoom = Room(4647, 5, 5);
        var crossroads = Room(4643, 5, 4);
        var eastHall = Room(4648, 6, 4);
        var eastEnd = Room(4647, 7, 4);
        var westHall = Room(4648, 4, 4);
        var westEnd = Room(4644, 3, 4);
        var lastStand = Room(4642, 4, 3);

        entrance.Connect(new(37, 21), firstTalk, new(4, 20), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        firstTalk.Connect(new(20, 38), secondTalk, new(22, 4), locked: false);
        firstTalk.OnEnter(r => r.Dialog(7132));

        secondTalk.Connect(new(4, 23), thirdTalk, new(37, 21), locked: false);
        secondTalk.OnEnter(r => r.Dialog(7133));

        var (_, troupeEast) = thirdTalk.Connect(new(4, 22), troupe, new(38, 23), locked: false, backLocked: true);
        thirdTalk.OnEnter(r => r.Dialog(7134));

        // The troupe joins the party here and must be kept alive to the end.
        var (troupeNorth, firstBattleSouth) = troupe.Connect(new(22, 4), firstBattle, new(22, 37));
        troupe.Spawn(Npc(460).At(27, 21).Escort());
        troupe.OnEnter(r => r.Dialog(7135))
            .OnDialogClosed(7135, r => r
                .Spawn(
                    Monster(188).At(30, 23),
                    Monster(188).At(21, 18).Bonus())
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnKills(1, r => r.Spawn(Monster(446).At(26, 15)))
            .OnKills(3, r => r.Spawn(Monster(447).At(16, 15), Monster(446).At(21, 28)))
            .OnKills(5, r => r.Spawn(Monster(447).At(16, 24), Monster(447).At(21, 11)))
            .OnCleared(r => r
                .OpenDoor(troupeNorth, troupeEast)
                .Say(Game18NConstString.QuickMissionComplete));

        var (firstBattleNorth, secondBattleSouth) = firstBattle.Connect(new(21, 5), secondBattle, new(21, 38));
        firstBattle.Spawn(
                Monster(188).At(30, 23),
                Monster(446).At(18, 21).Bonus())
            .OnKills(2, r => r.Spawn(Monster(188).At(21, 31)))
            .OnKills(3, r => r.Spawn(Monster(188).At(18, 26), Monster(446).At(25, 17)))
            .OnKills(4, r => r.Spawn(Monster(446).At(13, 32)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(firstBattleNorth, firstBattleSouth)
                .Say(Game18NConstString.QuickMissionComplete));

        var (secondBattleEast, thirdBattleWest) = secondBattle.Connect(new(38, 20), thirdBattle, new(4, 22));
        secondBattle.Spawn(
                Monster(188).At(32, 34),
                Monster(188).At(26, 35).Bonus())
            .OnKills(2, r => r.Spawn(Monster(447).At(29, 27), Monster(446).At(31, 19)))
            .OnKills(4, r => r.Spawn(Monster(446).At(19, 23), Monster(447).At(24, 30)))
            .OnKills(6, r => r.Spawn(Monster(446).At(15, 33), Monster(447).At(25, 17)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .OpenDoor(secondBattleEast, secondBattleSouth)
                .Dialog(7136));

        var (thirdBattleEast, _) = thirdBattle.Connect(new(37, 21), keyRoom, new(4, 23));
        thirdBattle.Spawn(
                Monster(188).At(26, 26),
                Monster(188).At(18, 29).Bonus())
            .OnKills(2, r => r.Spawn(Monster(447).At(12, 25), Monster(446).At(25, 20)))
            .OnKills(4, r => r.Spawn(Monster(446).At(15, 20), Monster(447).At(30, 22)))
            .OnKills(5, r => r.Spawn(Monster(447).At(19, 14)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(thirdBattleEast, thirdBattleWest)
                .Say(Game18NConstString.QuickMissionComplete));

        // Its way back never opens; the sealed key opens its way on and the way to the exit room.
        var (keyRoomNorth, _) = keyRoom.Connect(new(22, 4), crossroads, new(22, 37));

        // Its way back to the key room never opens.
        crossroads.Connect(new(36, 21), eastHall, new(4, 21), locked: false);
        crossroads.Connect(new(5, 21), westHall, new(38, 21), locked: false);

        eastHall.Connect(new(38, 21), eastEnd, new(4, 23), locked: false);
        eastHall.Spawn(
                Monster(446).At(32, 26),
                Monster(447).At(21, 31),
                Monster(188).At(12, 22).Bonus(),
                Monster(188).At(10, 16))
            .OnKills(2, r => r.Spawn(Monster(446).At(23, 17)));

        eastEnd.Spawn(
                Monster(188).At(23, 16).Bonus(),
                Monster(446).At(19, 21),
                Monster(447).At(8, 17))
            .OnKills(2, r => r.Spawn(Monster(447).At(27, 29)));

        var (westHallNorth, _) = westHall.Connect(new(20, 4), lastStand, new(22, 37));
        westHall.Connect(new(4, 21), westEnd, new(38, 23), locked: false);
        westHall.Spawn(
                Monster(447).At(19, 22).Bonus(),
                Monster(446).At(15, 16))
            .OnKills(2, r => r.Spawn(Monster(447).At(12, 20), Monster(446).At(29, 21)))
            .OnKills(3, r => r.Spawn(Monster(446).At(13, 28)))
            .OnKills(4, r => r.Spawn(Monster(447).At(24, 16)));

        keyRoom.KeyAnywhere(1057)
            .OnUse(r => r
                .Unlock(keyRoomNorth)
                .Say(Game18NConstString.DoorOpenedSomewhere)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.FindKey)
                .In(westHall)
                .Unlock(westHallNorth));

        westEnd.Spawn(Monster(188).At(35, 25).Bonus())
            .OnKills(1, r => r.Spawn(Monster(447).At(21, 20), Monster(446).At(24, 18)))
            .OnKills(2, r => r.Spawn(Monster(447).At(16, 13), Monster(446).At(29, 24)))
            .OnKills(4, r => r.Spawn(Monster(447).At(18, 27), Monster(446).At(27, 13)));

        // The last stand sends a wave every 30 seconds for two and a half minutes, then opens the exit.
        var exit = lastStand.Exit(new(21, 5));
        exit.OnReached(r => r.Say(Game18NConstString.PleaseWait));
        lastStand.OnEnter(r => r.StartRoomClock(TimeSpan.FromSeconds(150)))
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(188).At(20, 30), Monster(188).At(10, 20), Monster(447).At(33, 27))
                .Say(Game18NConstString.EnemiesReinforcements), times: 1)
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(188).At(21, 10), Monster(188).At(24, 38), Monster(447).At(24, 32))
                .Say(Game18NConstString.EnemiesReinforcements), from: TimeSpan.FromSeconds(30), times: 1)
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(188).At(18, 27), Monster(188).At(10, 36), Monster(446).At(20, 20), Monster(447).At(31, 33))
                .Say(Game18NConstString.EnemiesReinforcements), from: TimeSpan.FromSeconds(60), times: 1)
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(188).At(17, 14), Monster(188).At(15, 38))
                .Say(Game18NConstString.EnemiesReinforcements), from: TimeSpan.FromSeconds(90), times: 1)
            .Every(TimeSpan.FromSeconds(30), r => r
                .Spawn(Monster(188).At(28, 10), Monster(188).At(32, 36))
                .Say(Game18NConstString.EnemiesReinforcements), from: TimeSpan.FromSeconds(120), times: 1)
            .OnClockOut(r => r
                .OpenDoor(exit)
                .Dialog(7138));
    }
}

return new TimeSpace72();
