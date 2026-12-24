public class TimeSpace22 : TimeSpaceScript
{
    public TimeSpace22() : base(22, LanguageKey.TIMESPACE_22_TITLE)
    {
        Levels(32, 99);
        MonsterLevel(338, 30);
        Start(9, 10);
        Requires(1012, 3);
        Lives(3);
        ProtectNpc();
        Objective(ObjectiveKind.Conversation, 6114, 1);
        Clock(TimeSpan.FromSeconds(300));
        Draw(180, 1);
        Draw(181, 1);
        Special(1028, 10);
        Reward(2131, 1);
        Reward(1087, 1);
        Reputation(320);

        var entrance = Room(5203, 6, 9);
        var firstFight = Room(5203, 5, 9);
        var passage = Room(5203, 4, 9);
        var secondFight = Room(5203, 4, 8);
        var turn = Room(5203, 3, 8);
        var thirdFight = Room(5203, 2, 8);
        var bend = Room(5203, 2, 7);
        var fourthFight = Room(5203, 3, 7);
        var hallway = Room(5203, 4, 7);
        var guardPost = Room(5203, 5, 7);
        var companion = Room(5203, 5, 6);
        var firstAmbush = Room(5203, 6, 6);
        var secondAmbush = Room(5203, 7, 6);
        var thirdAmbush = Room(5203, 7, 7);
        var fourthAmbush = Room(5203, 7, 8);
        var way = Room(5203, 7, 9);

        var (_, firstFightToEntrance) = entrance.Connect(new(1, 12), firstFight, new(23, 12), locked: false, backLocked: true);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        var (firstFightToPassage, _) = firstFight.Connect(new(1, 12), passage, new(23, 12));
        firstFight.Spawn(Npc(311).At(15, 22), Npc(311).At(15, 19), Npc(311).At(15, 14), Npc(311).At(15, 11), Npc(311).At(15, 8), Npc(311).At(15, 7));
        firstFight.OnEnter(r => r.Dialog(6114))
            .OnDialogClosed(6114, r => r
                .Spawn(
                    Monster(114).At(15, 21),
                    Monster(114).At(15, 12),
                    Monster(120).At(15, 9),
                    Monster(120).At(13, 17),
                    Monster(114).At(10, 12))
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .OpenDoor(firstFightToPassage, firstFightToEntrance)
                .Say(LanguageKey.TIMESPACE_ENEMY_DEFEATED));
        firstFight.OnKills(1, r => r.Spawn(Monster(114).At(6, 12), Monster(114).At(9, 13), Monster(114).At(9, 17)))
            .OnKills(3, r => r.Spawn(Monster(120).At(6, 14), Monster(120).At(9, 15)));

        var (_, secondFightToPassage) = passage.Connect(new(12, 1), secondFight, new(12, 23), locked: false, backLocked: true);

        var (secondFightToTurn, _) = secondFight.Connect(new(1, 12), turn, new(23, 12), backLocked: false);
        secondFight.Spawn(Npc(311).At(14, 23), Npc(311).At(14, 20), Npc(311).At(14, 16), Npc(311).At(14, 13), Npc(311).At(14, 9), Npc(311).At(14, 6));
        secondFight.OnEnter(r => r.Dialog(6114))
            .OnDialogClosed(6114, r => r
                .Spawn(
                    Monster(120).At(15, 20),
                    Monster(120).At(15, 13),
                    Monster(120).At(15, 9),
                    Monster(117).At(11, 17),
                    Monster(114).At(11, 8),
                    Monster(114).At(10, 20),
                    Monster(117).At(9, 23),
                    Monster(114).At(9, 10),
                    Monster(117).At(9, 6).Bonus(),
                    Monster(114).At(8, 17),
                    Monster(117).At(8, 12))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Unlock(secondFightToPassage, secondFightToTurn)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, thirdFightToTurn) = turn.Connect(new(1, 12), thirdFight, new(23, 12), locked: false, backLocked: true);

        var (thirdFightToBend, _) = thirdFight.Connect(new(12, 1), bend, new(12, 23), backLocked: false);
        thirdFight.Spawn(Npc(311).At(15, 23), Npc(311).At(15, 22), Npc(311).At(15, 21), Npc(311).At(15, 18), Npc(311).At(15, 14), Npc(311).At(15, 9), Npc(311).At(15, 7), Npc(311).At(15, 6));
        thirdFight.OnEnter(r => r.Dialog(6114))
            .OnDialogClosed(6114, r => r
                .Spawn(
                    Monster(120).At(14, 19),
                    Monster(120).At(14, 11),
                    Monster(114).At(11, 22),
                    Monster(114).At(11, 21),
                    Monster(114).At(11, 17),
                    Monster(114).At(11, 14),
                    Monster(114).At(11, 10),
                    Monster(114).At(11, 7),
                    Monster(120).At(8, 17),
                    Monster(120).At(8, 15).Bonus(),
                    Monster(120).At(8, 11),
                    Monster(117).At(6, 8),
                    Monster(117).At(5, 13),
                    Monster(117).At(5, 11),
                    Monster(117).At(4, 13))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Unlock(thirdFightToTurn, thirdFightToBend)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var (_, fourthFightToBend) = bend.Connect(new(23, 12), fourthFight, new(1, 12), locked: false, backLocked: true);

        var (fourthFightToHallway, _) = fourthFight.Connect(new(23, 12), hallway, new(1, 12), backLocked: false);
        fourthFight.Spawn(Npc(311).At(12, 16), Npc(311).At(11, 13), Npc(311).At(10, 23), Npc(311).At(10, 6), Npc(311).At(9, 21), Npc(311).At(9, 18), Npc(311).At(9, 15), Npc(311).At(9, 11), Npc(311).At(9, 8));
        fourthFight.OnEnter(r => r.Dialog(6115))
            .OnDialogClosed(6115, r => r
                .Spawn(
                    Monster(114).At(22, 13),
                    Monster(114).At(22, 12),
                    Monster(114).At(22, 10),
                    Monster(114).At(20, 13),
                    Monster(117).At(19, 12),
                    Monster(117).At(14, 23),
                    Monster(120).At(14, 21),
                    Monster(120).At(14, 19),
                    Monster(120).At(14, 15),
                    Monster(120).At(14, 12).Bonus(),
                    Monster(120).At(14, 8),
                    Monster(117).At(14, 8),
                    Monster(117).At(14, 6))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Unlock(fourthFightToBend, fourthFightToHallway)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        hallway.Connect(new(23, 12), guardPost, new(1, 12), locked: false, backLocked: true);

        var (guardPostToCompanion, _) = guardPost.Connect(new(12, 1), companion, new(12, 23));
        guardPost.Spawn(
            Monster(120).At(22, 13).Bonus(),
            Monster(120).At(20, 14),
            Monster(120).At(13, 10),
            Monster(120).At(12, 21),
            Monster(120).At(9, 14));
        guardPost.Spawn(Npc(311).At(23, 14), Npc(311).At(20, 13), Npc(311).At(15, 18), Npc(311).At(14, 23), Npc(311).At(15, 19), Npc(311).At(11, 8), Npc(311).At(10, 18), Npc(311).At(7, 15), Npc(311).At(9, 11), Npc(311).At(9, 7), Npc(311).At(9, 6));
        guardPost.OnCleared(r => r
                .OpenDoor(guardPostToCompanion)
                .Dialog(6116))
            .OnDialogClosed(6116, r => r.Say(Game18NConstString.NewGoal));

        var (companionToFirstAmbush, _) = companion.Connect(new(23, 12), firstAmbush, new(1, 12));
        companion.Spawn(Npc(318).At(10, 15).Escort());
        companion.OnEnter(r => r.Dialog(6117))
            .OnDialogClosed(6117, r => r
                .Spawn(
                    Monster(338).At(14, 19),
                    Monster(338).At(14, 18),
                    Monster(338).At(14, 10),
                    Monster(338).At(13, 16),
                    Monster(338).At(13, 14),
                    Monster(338).At(13, 12))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Unlock(companionToFirstAmbush)
                .AddTime(TimeSpan.FromSeconds(150))
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var (firstAmbushToSecond, _) = firstAmbush.Connect(new(23, 12), secondAmbush, new(1, 12));
        firstAmbush.Spawn(
            Monster(338).At(12, 22),
            Monster(338).At(10, 19).Bonus(),
            Monster(338).At(13, 16),
            Monster(338).At(10, 11),
            Monster(338).At(12, 9));
        firstAmbush.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(firstAmbushToSecond)
                .Say(Game18NConstString.QuickMissionComplete));

        var (secondAmbushToThird, _) = secondAmbush.Connect(new(12, 23), thirdAmbush, new(12, 1));
        secondAmbush.Spawn(
            Monster(338).At(13, 15),
            Monster(338).At(13, 9),
            Monster(338).At(12, 19),
            Monster(338).At(12, 12));
        secondAmbush.OnKills(3, r => r.Spawn(Monster(338).At(12, 13), Monster(338).At(12, 21)))
            .OnKills(4, r => r.Spawn(Monster(338).At(13, 17)));
        secondAmbush.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(secondAmbushToThird)
                .AddTime(TimeSpan.FromSeconds(100))
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var (thirdAmbushToFourth, _) = thirdAmbush.Connect(new(12, 23), fourthAmbush, new(12, 1));
        thirdAmbush.Spawn(
            Monster(338).At(14, 21),
            Monster(338).At(11, 18),
            Monster(338).At(10, 21),
            Monster(338).At(7, 16));
        thirdAmbush.OnKills(2, r => r.Spawn(Monster(338).At(15, 18)))
            .OnKills(3, r => r.Spawn(Monster(338).At(19, 11)))
            .OnKills(4, r => r.Spawn(Monster(338).At(20, 13).Bonus()))
            .OnKills(5, r => r.Spawn(Monster(338).At(23, 12), Monster(338).At(23, 13)));
        thirdAmbush.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(thirdAmbushToFourth)
                .Say(Game18NConstString.QuickMissionComplete));

        var (fourthAmbushToWay, _) = fourthAmbush.Connect(new(12, 23), way, new(12, 1));
        fourthAmbush.Spawn(
            Monster(338).At(13, 17),
            Monster(338).At(9, 20).Bonus(),
            Monster(338).At(9, 17));
        fourthAmbush.OnKills(2, r => r.Spawn(Monster(338).At(13, 20)))
            .OnKills(3, r => r.Spawn(Monster(338).At(17, 12), Monster(338).At(18, 13), Monster(338).At(21, 12)))
            .OnKills(5, r => r.Spawn(Monster(338).At(23, 12)));
        fourthAmbush.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(fourthAmbushToWay)
                .Say(Game18NConstString.QuickMissionComplete));

        var exit = way.Exit(new(12, 23));
        way.OnEnter(r => r
            .OpenDoor(exit)
            .Dialog(6118)
            .Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace22();
