public class TimeSpace69 : TimeSpaceScript
{
    public TimeSpace69() : base(69, "Le combat contre Treekun")
    {
        Levels(71, 99);
        Start(10, 10);
        Requires(1012, 7);
        Lives(2);
        Clock(TimeSpan.FromSeconds(1800));
        Objective(ObjectiveKind.KillMonster, 466, 1);
        Objective(ObjectiveKind.Conversation, 7120, 1);
        Draw(1012, 5);
        Draw(1013, 3);
        Draw(2218, 3);
        GoldPerKill(241.4m);
        Reputation(710);

        // One column of eleven rooms on the same map, from the bottom up.
        var entrance = Room(4642, 5, 11);
        var firstHall = Room(4642, 5, 10);
        var firstBattle = Room(4642, 5, 9);
        var secondBattle = Room(4642, 5, 8);
        var secondHall = Room(4642, 5, 7);
        var thirdBattle = Room(4642, 5, 6);
        var fourthBattle = Room(4642, 5, 5);
        var firstYaks = Room(4642, 5, 4);
        var secondYaks = Room(4642, 5, 3);
        var treekun = Room(4642, 5, 2);
        var clearing = Room(4642, 5, 1);

        entrance.Portal(new(21, 5), firstHall, new(22, 37), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        firstHall.Portal(new(21, 5), firstBattle, new(22, 37), locked: false);
        firstHall.Portal(new(22, 37), entrance, new(21, 5), locked: false);
        firstHall.Spawn(
                Monster(182).At(23, 31),
                Monster(182).At(22, 35),
                Monster(182).At(15, 16).Bonus(),
                Monster(182).At(17, 10))
            .OnKills(2, r => r.Spawn(Monster(180).At(25, 12)));

        var firstBattleNorth = firstBattle.Portal(new(21, 5), secondBattle, new(22, 37));
        firstBattle.Portal(new(22, 37), firstHall, new(21, 5), locked: false);
        firstBattle.Spawn(
                Monster(173).At(27, 23),
                Monster(173).At(22, 23).Bonus(),
                Monster(173).At(17, 22))
            .OnKills(3, r => r.Spawn(Monster(180).At(18, 31), Monster(182).At(26, 16)))
            .OnKills(4, r => r.Spawn(Monster(180).At(16, 14), Monster(180).At(27, 33)))
            .OnKills(5, r => r.Spawn(Monster(173).At(21, 17), Monster(173).At(22, 27)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(firstBattleNorth)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var secondBattleNorth = secondBattle.Portal(new(21, 5), secondHall, new(22, 37));
        secondBattle.Portal(new(22, 37), firstBattle, new(21, 5), locked: false);
        secondBattle.Spawn(
                Monster(186).At(24, 12),
                Monster(182).At(25, 26).Bonus(),
                Monster(182).At(20, 17))
            .OnKills(1, r => r.Spawn(Monster(183).At(15, 23), Monster(186).At(18, 31)))
            .OnKills(3, r => r.Spawn(Monster(186).At(25, 18)))
            .OnKills(4, r => r.Spawn(Monster(186).At(14, 13), Monster(186).At(21, 23)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(secondBattleNorth)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        secondHall.Portal(new(21, 5), thirdBattle, new(22, 37), locked: false);
        secondHall.Portal(new(22, 37), secondBattle, new(21, 5), locked: false);
        secondHall.Spawn(
                Monster(182).At(20, 24).Bonus(),
                Monster(182).At(15, 16),
                Monster(182).At(14, 24))
            .OnKills(2, r => r.Spawn(Monster(182).At(30, 25)))
            .OnKills(3, r => r.Spawn(Monster(179).At(15, 30), Monster(182).At(21, 31), Monster(180).At(23, 17)))
            .OnKills(5, r => r.Spawn(Monster(179).At(19, 14), Monster(182).At(26, 21)));

        var thirdBattleNorth = thirdBattle.Portal(new(21, 5), fourthBattle, new(22, 37));
        thirdBattle.Portal(new(22, 37), secondHall, new(21, 5), locked: false);
        thirdBattle.Spawn(
                Monster(186).At(24, 16),
                Monster(182).At(19, 22),
                Monster(182).At(14, 14).Bonus())
            .OnKills(2, r => r.Spawn(Monster(182).At(17, 15)))
            .OnKills(3, r => r.Spawn(Monster(188).At(16, 11)))
            .OnKills(4, r => r.Spawn(Monster(186).At(23, 28), Monster(186).At(26, 20)))
            .OnKills(5, r => r.Spawn(Monster(182).At(17, 27), Monster(182).At(26, 25)))
            .OnKills(6, r => r.Spawn(Monster(188).At(14, 22)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(thirdBattleNorth)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var fourthBattleNorth = fourthBattle.Portal(new(21, 5), firstYaks, new(22, 37));
        fourthBattle.Portal(new(22, 37), thirdBattle, new(21, 5), locked: false);
        fourthBattle.Spawn(
                Monster(173).At(24, 20),
                Monster(173).At(22, 28),
                Monster(173).At(19, 25).Bonus(),
                Monster(192).At(18, 20),
                Monster(173).At(17, 31))
            .OnKills(2, r => r.Spawn(Monster(192).At(15, 23)))
            .OnKills(6, r => r.Spawn(Monster(192).At(24, 32), Monster(192).At(26, 25)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(fourthBattleNorth)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        // The yaks' room talks first; the fight starts as the talk is closed and ends as the warrior yak
        // falls, the mages still standing walking off.
        var firstYaksNorth = firstYaks.Portal(new(21, 5), secondYaks, new(22, 37));
        var firstYaksSouth = firstYaks.Portal(new(22, 37), fourthBattle, new(21, 5));
        firstYaks.ClearedAfter(1, 446)
            .OnKills(3, r => r.Spawn(Monster(446).At(21, 16), Monster(447).At(16, 12)))
            .OnKills(5, r => r.Spawn(Monster(447).At(22, 26), Monster(447).At(26, 12)))
            .OnEnter(r => r.Dialog(7120))
            .OnDialogClosed(7120, r => r
                .Spawn(
                    Monster(188).At(26, 21).Bonus(),
                    Monster(188).At(19, 20),
                    Monster(182).At(15, 23))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Dismiss()
                .Unlock(firstYaksNorth, firstYaksSouth)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        // Ends as the mage yak falls, the warrior still standing walking off.
        var secondYaksNorth = secondYaks.Portal(new(21, 5), treekun, new(22, 37));
        var secondYaksSouth = secondYaks.Portal(new(22, 37), firstYaks, new(21, 5));
        secondYaks.Spawn(
                Monster(192).At(25, 25),
                Monster(193).At(13, 21).Bonus())
            .ClearedAfter(1, 447)
            .OnKills(2, r => r.Spawn(Monster(192).At(18, 24), Monster(193).At(20, 22)))
            .OnKills(3, r => r.Spawn(Monster(447).At(21, 13), Monster(446).At(13, 16)))
            .OnKills(6, r => r.Spawn(Monster(446).At(27, 21)))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Dismiss()
                .Unlock(secondYaksNorth, secondYaksSouth)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        // Treekun comes with the third wave; its fall ends the fight and sends its yaks away.
        var treekunNorth = treekun.Portal(new(21, 5), clearing, new(22, 37));
        var treekunSouth = treekun.Portal(new(22, 37), secondYaks, new(21, 5));
        treekun.ClearedAfter(1, 466)
            .OnKills(1, r => r.Spawn(Monster(446).At(15, 15)))
            .OnKills(2, r => r.Spawn(Monster(447).At(25, 15)))
            .OnKills(3, r => r.Spawn(Monster(466).At(20, 9), Monster(447).At(12, 7), Monster(446).At(29, 10)))
            .OnEnter(r => r.Dialog(7121))
            .OnDialogClosed(7121, r => r
                .Spawn(Monster(179).At(12, 21).Bonus())
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Dismiss()
                .Unlock(treekunNorth, treekunSouth)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7122)
                .Say(Game18NConstString.NewGoal));

        clearing.Portal(new(22, 37), treekun, new(21, 5), locked: false);
        clearing.Exit(new(21, 5), locked: false);
        clearing.OnEnter(r => r.Dialog(7123).Say(Game18NConstString.NewGoal))
            .OnDialogClosed(7123, r => r.Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace69();
