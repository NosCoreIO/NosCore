// Unknowns:
// - The Enkidus (483) sent to rooms (4, 8), (1, 10) and (4, 10) landed on other cells in each try, so
//   they come Anywhere; those of rooms (3, 8) and (1, 9) are kept on the cells seen.
// - The maple devils (191) call five strong mosquitoes (427) by their own skill; the script does not.
//   In room (2, 10) the second kill that brought its wave was one of those mosquitoes.
public class TimeSpace73 : TimeSpaceScript
{
    public TimeSpace73() : base(73, LanguageKey.TIMESPACE_73_TITLE)
    {
        Levels(75, 99);
        Start(19, 17);
        Requires(1012, 8);
        Lives(2);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(1500));
        Objective(ObjectiveKind.KillMonster, 483, 10);
        Draw(1012, 5);
        Draw(1013, 3);
        Draw(2226, 2);
        GoldPerKill(255m);
        Reputation(1125);

        var entrance = Room(4652, 4, 5);
        var firstHall = Room(4652, 3, 5);
        var meeting = Room(4656, 2, 5);
        var recturus = Room(4653, 2, 6);
        var westBend = Room(4655, 2, 7);
        var westTurn = Room(4657, 3, 7);
        var ambush = Room(4653, 3, 8);
        var crossroads = Room(4654, 3, 9);
        var eastHall = Room(4652, 4, 9);
        var eastBend = Room(4658, 5, 9);
        var eastTurn = Room(4657, 5, 8);
        var eastBattle = Room(4655, 4, 8);
        var westPassage = Room(4655, 2, 9);
        var westHall = Room(4657, 2, 8);
        var farHall = Room(4656, 1, 8);
        var farBattle = Room(4658, 1, 9);
        var southBattle = Room(4659, 3, 10);
        var southHall = Room(4652, 2, 10);
        var southWestBattle = Room(4656, 1, 10);
        var lastBattle = Room(4652, 4, 10);

        entrance.Connect(new(4, 21), firstHall, new(38, 21), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        firstHall.Connect(new(4, 21), meeting, new(38, 21), locked: false);
        firstHall.Spawn(
                Monster(177).At(34, 25),
                Monster(177).At(17, 25),
                Monster(177).At(14, 15).Bonus())
            .OnKills(1, r => r.Spawn(Monster(177).At(28, 18)))
            .OnKills(2, r => r.Spawn(Monster(177).At(9, 28), Monster(177).At(19, 20)));

        var (_, recturusNorth) = meeting.Connect(new(17, 38), recturus, new(22, 4), locked: false, backLocked: true);
        meeting.Spawn(Npc(463).At(23, 23));
        meeting.OnEnter(r => r.Dialog(7139).Say(Game18NConstString.NewGoal));

        // Recturus joins the party here and must be kept alive to the end.
        var (recturusSouth, _) = recturus.Connect(new(22, 38), westBend, new(21, 4), backLocked: false);
        recturus.Spawn(Npc(464).At(21, 8).Escort());
        recturus.Spawn(
                Monster(177).At(25, 20).Bonus(),
                Monster(177).At(17, 19))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .OpenDoor(recturusNorth, recturusSouth)
                .Dialog(7140));

        westBend.Connect(new(38, 24), westTurn, new(4, 18), locked: false);
        westBend.Spawn(
                Monster(177).At(30, 18).Bonus(),
                Monster(478).At(27, 34),
                Monster(177).At(11, 15))
            .OnKills(1, r => r.Spawn(Monster(177).At(23, 15)))
            .OnKills(2, r => r.Spawn(Monster(478).At(12, 22)))
            .OnKills(3, r => r.Spawn(Monster(478).At(20, 26), Monster(177).At(32, 24)));

        var (_, ambushNorth) = westTurn.Connect(new(23, 38), ambush, new(22, 4), locked: false, backLocked: true);
        westTurn.Spawn(
                Monster(193).At(28, 25),
                Monster(193).At(19, 28).Bonus(),
                Monster(193).At(11, 19))
            .OnKills(2, r => r.Spawn(Monster(193).At(21, 12), Monster(191).At(27, 19)));

        var (ambushSouth, _) = ambush.Connect(new(22, 38), crossroads, new(21, 5), backLocked: false);
        ambush.OnEnter(r => r.Dialog(7141))
            .OnDialogClosed(7141, r => r
                .Spawn(
                    Monster(177).At(28, 16).Bonus(),
                    Monster(483).At(21, 23))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS)
                .Say(Game18NConstString.NewGoal))
            .OnKills(1, r => r.Spawn(Monster(177).At(22, 15)))
            .OnKills(2, r => r.Spawn(Monster(177).At(15, 16)))
            .OnKills(4, r => r.Spawn(Monster(177).At(21, 32), Monster(483).At(27, 27)))
            .OnKills(6, r => r.Spawn(Monster(177).At(11, 22), Monster(483).At(16, 26), Monster(177).At(30, 22)))
            .OnCleared(r => r
                .OpenDoor(ambushNorth, ambushSouth)
                .Dialog(7142));

        crossroads.Connect(new(39, 21), eastHall, new(4, 21), locked: false);
        crossroads.Connect(new(19, 39), southBattle, new(21, 4), locked: false);
        crossroads.Connect(new(4, 18), westPassage, new(38, 24), locked: false);
        crossroads.Spawn(
                Monster(177).At(31, 33).Bonus(),
                Monster(177).At(24, 11),
                Monster(469).At(20, 25),
                Monster(181).At(19, 13))
            .OnKills(1, r => r.Spawn(Monster(177).At(10, 20), Monster(177).At(14, 31)))
            .OnKills(2, r => r.Spawn(Monster(181).At(30, 26)));

        eastHall.Connect(new(38, 21), eastBend, new(4, 21), locked: false);
        eastHall.Spawn(
                Monster(177).At(34, 14).Bonus(),
                Monster(177).At(22, 18),
                Monster(177).At(9, 24))
            .OnKills(2, r => r.Spawn(Monster(177).At(19, 13), Monster(177).At(20, 27), Monster(177).At(29, 23)));

        eastBend.Connect(new(25, 4), eastTurn, new(23, 38), locked: false);
        eastBend.Spawn(
                Monster(177).At(30, 21).Bonus(),
                Monster(181).At(25, 16),
                Monster(181).At(8, 24),
                Monster(181).At(8, 18))
            .OnKills(1, r => r.Spawn(Monster(181).At(23, 27)))
            .OnKills(2, r => r.Spawn(Monster(177).At(16, 11), Monster(177).At(17, 24)));

        var (_, eastBattleDoor) = eastTurn.Connect(new(4, 18), eastBattle, new(38, 24), locked: false, backLocked: true);
        eastTurn.Spawn(
                Monster(193).At(30, 29).Bonus(),
                Monster(193).At(16, 12),
                Monster(193).At(14, 29))
            .OnKills(1, r => r.Spawn(Monster(191).At(23, 23)))
            .OnKills(2, r => r.Spawn(Monster(193).At(23, 29)));

        eastBattle.Spawn(
                Monster(193).At(25, 25).Bonus(),
                Monster(193).At(17, 21))
            .OnKills(2, r => r.Spawn(Monster(192).At(19, 16), Monster(192).At(26, 17)))
            .OnKills(4, r => r.Spawn(Monster(483).Anywhere().Count(3)))
            .OnKills(5, r => r.Spawn(Monster(192).At(21, 29), Monster(192).At(29, 12)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(eastBattleDoor)
                .Say(Game18NConstString.QuickMissionComplete));

        westPassage.Connect(new(21, 4), westHall, new(23, 38), locked: false);

        westHall.Connect(new(4, 18), farHall, new(38, 21), locked: false);
        westHall.Spawn(
                Monster(177).At(27, 16),
                Monster(181).At(18, 31).Bonus(),
                Monster(469).At(14, 24))
            .OnKills(1, r => r.Spawn(Monster(469).At(22, 23)))
            .OnKills(2, r => r.Spawn(Monster(177).At(12, 14), Monster(177).At(18, 23), Monster(177).At(23, 30)));

        var (_, farBattleDoor) = farHall.Connect(new(17, 38), farBattle, new(25, 4), locked: false, backLocked: true);
        farHall.Spawn(
                Monster(192).At(26, 19).Bonus(),
                Monster(469).At(19, 27))
            .OnKills(1, r => r.Spawn(Monster(193).At(20, 34), Monster(193).At(31, 28)))
            .OnKills(2, r => r.Spawn(Monster(193).At(12, 26), Monster(192).At(19, 18)));

        farBattle.Spawn(
                Monster(193).At(23, 8),
                Monster(469).At(19, 17).Bonus())
            .OnKills(2, r => r.Spawn(Monster(483).At(26, 28), Monster(483).At(15, 24)))
            .OnKills(3, r => r.Spawn(Monster(193).At(11, 25)))
            .OnKills(4, r => r.Spawn(Monster(469).At(26, 24)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(farBattleDoor)
                .Say(Game18NConstString.QuickMissionComplete));

        var (southBattleEast, lastBattleWest) = southBattle.Connect(new(38, 23), lastBattle, new(4, 21));
        southBattle.Connect(new(4, 20), southHall, new(38, 21), locked: false);
        southBattle.Spawn(
                Monster(469).At(25, 24),
                Monster(193).At(12, 27).Bonus())
            .OnKills(2, r => r.Spawn(Monster(193).At(21, 20), Monster(193).At(30, 30)))
            .OnKills(4, r => r.Spawn(Monster(193).At(15, 10)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(southBattleEast)
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, southWestBattleDoor) = southHall.Connect(new(4, 21), southWestBattle, new(38, 21), locked: false, backLocked: true);
        southHall.Spawn(
                Monster(191).At(12, 14),
                Monster(193).At(11, 24).Bonus())
            .OnKills(2, r => r.Spawn(Monster(193).At(19, 29), Monster(177).At(27, 25), Monster(193).At(33, 14)));

        southWestBattle.Spawn(
                Monster(193).At(23, 33),
                Monster(469).At(18, 27).Bonus())
            .OnKills(2, r => r.Spawn(Monster(483).Anywhere().Count(2)))
            .OnKills(3, r => r.Spawn(Monster(193).At(22, 15), Monster(469).At(28, 26)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(southWestBattleDoor)
                .Say(Game18NConstString.QuickMissionComplete));

        var exit = lastBattle.Exit(new(38, 21));
        exit.OnReached(r => r.Say(Game18NConstString.PleaseWait));
        lastBattle.Spawn(
                Monster(192).At(29, 29).Bonus(),
                Monster(192).At(30, 19),
                Monster(469).At(21, 25))
            .OnKills(3, r => r.Spawn(Monster(193).At(13, 27), Monster(193).At(25, 12)))
            .OnKills(5, r => r.Spawn(Monster(483).Anywhere().Count(2), Monster(469).At(23, 24)))
            .OnKills(6, r => r.Spawn(Monster(192).At(18, 17)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(exit)
                .OpenDoor(lastBattleWest)
                .Say(Game18NConstString.QuickMissionComplete));
    }
}

return new TimeSpace73();
