public class TimeSpace668 : TimeSpaceScript
{
    public TimeSpace668() : base(668, LanguageKey.TIMESPACE_668_TITLE)
    {
        Levels(75, 99);
        Start(13, 15);
        Solo();
        Lives(3);
        Clock(TimeSpan.FromMinutes(20));
        Reputation(2100);
        Objective(ObjectiveKind.KillMonster, 2035, 1);
        Objective(ObjectiveKind.Conversation, [9561, 9564, 9567, 9568], 4);
        Reward(5508, 1);
        Reward(5509, 1);
        Reward(5510, 1);

        var entrance = Room(214, 5, 11);
        var gate = Room(218, 5, 10);
        var hunt = Room(214, 5, 9);
        var siege = Room(218, 5, 8);
        var firstPass = Room(214, 5, 7);
        var secondPass = Room(214, 5, 6);
        var firstAttack = Room(218, 5, 5);
        var secondAttack = Room(218, 5, 4);
        var thirdPass = Room(214, 5, 3);
        var heroes = Room(218, 5, 2);
        var lastFight = Room(218, 5, 1);
        var antechamber = Room(218, 5, 0);
        var lair = Room(218, 4, 0);

        entrance.Connect(new(16, 3), gate, new(12, 30), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        gate.Connect(new(20, 1), hunt, new(16, 38), locked: false, backLocked: true);
        gate.OnEnter(r => r.Dialog(9559).Say(Game18NConstString.NewGoal));

        var (huntOut, _) = hunt.Connect(new(16, 3), siege, new(12, 30));
        hunt.Spawn(Monster(2038).At(18, 29), Monster(2037).At(17, 20), Monster(2038).At(14, 26), Monster(2037).At(14, 15))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_HUNT_ALL_MONSTERS))
            .OnKills(3, r => r.Spawn(Monster(2037).At(12, 27), Monster(2038).At(13, 7)))
            .OnCleared(r => r
                .OpenDoor(huntOut)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dialog(9560));

        var (siegeOut, _) = siege.Connect(new(20, 1), firstPass, new(16, 38), backLocked: false);
        siege.Spawn(Npc(2041).At(14, 16).Escort())
            .OnEnter(r => r.Dialog(9561))
            .OnDialogClosed(9561, r => r
                .Spawn(Monster(2037).At(21, 18), Monster(2038).At(16, 9), Monster(2038).At(12, 22), Monster(2037).At(7, 12))
                .Objective(LanguageKey.TIMESPACE_GOAL_SAVE_SURROUNDED_IRENE)
                .Say(Game18NConstString.NewGoal))
            .OnKills(2, r => r.Spawn(
                Monster(2037).At(18, 23), Monster(2037).At(16, 23), Monster(2038).At(10, 15), Monster(2038).At(17, 13)))
            .OnCleared(r => r
                .OpenDoor(siegeOut)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dialog(9562));

        firstPass.Connect(new(16, 3), secondPass, new(16, 38), locked: false);
        firstPass.Spawn(
            Monster(2039).At(17, 27), Monster(2036).At(18, 19), Monster(2039).At(17, 6),
            Monster(2036).At(15, 12), Monster(2036).At(14, 30), Monster(2039).At(12, 17));

        secondPass.Connect(new(16, 3), firstAttack, new(12, 30), locked: false, backLocked: true);
        secondPass.Spawn(
            Monster(2036).At(19, 21), Monster(2039).At(17, 31), Monster(2039).At(16, 17),
            Monster(2036).At(14, 32), Monster(2039).At(15, 21), Monster(2036).At(14, 10));

        var (firstAttackOut, _) = firstAttack.Connect(new(20, 1), secondAttack, new(12, 30));
        firstAttack.Spawn(
                Monster(2039).At(9, 17), Monster(2039).At(13, 5), Monster(2038).At(19, 8), Monster(2038).At(7, 26),
                Monster(2037).At(7, 18), Monster(2037).At(23, 19), Monster(2037).At(7, 26), Monster(2037).At(8, 13),
                Monster(2036).At(23, 17), Monster(2036).At(20, 27))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_ATTACKING))
            .OnKills(5, r => r.Spawn(
                Monster(2038).At(6, 5), Monster(2038).At(10, 15), Monster(2039).At(26, 16), Monster(2039).At(10, 17)))
            .OnCleared(r => r
                .OpenDoor(firstAttackOut)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dialog(9563));

        var (secondAttackOut, _) = secondAttack.Connect(new(20, 1), thirdPass, new(16, 38), backLocked: false);
        secondAttack.Spawn(
                Monster(2039).At(12, 11), Monster(2039).At(23, 14), Monster(2038).At(23, 27), Monster(2038).At(13, 13),
                Monster(2038).At(26, 10), Monster(2037).At(20, 15), Monster(2037).At(21, 7), Monster(2037).At(27, 9),
                Monster(2036).At(14, 13), Monster(2036).At(18, 26))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_ATTACKING))
            .OnKills(5, r => r.Spawn(
                Monster(2037).At(18, 14), Monster(2038).At(10, 24), Monster(2039).At(6, 26), Monster(2039).At(16, 21)))
            .OnCleared(r => r
                .OpenDoor(secondAttackOut)
                .Say(Game18NConstString.QuickMissionComplete));

        thirdPass.Connect(new(16, 3), heroes, new(12, 30), locked: false, backLocked: true);
        thirdPass.Spawn(Monster(2039).At(19, 12), Monster(2039).At(14, 20), Monster(2036).At(16, 11));

        var (heroesOut, _) = heroes.Connect(new(20, 1), lastFight, new(12, 30));
        heroes.Spawn(Npc(2042).At(9, 29).Escort(), Npc(2040).At(8, 29).Escort())
            .OnEnter(r => r.Dialog(9564))
            .OnDialogClosed(9564, r => r
                .Spawn(
                    Monster(2038).At(26, 14), Monster(2039).At(23, 15), Monster(2037).At(23, 12), Monster(2036).At(21, 9),
                    Monster(2038).At(19, 13), Monster(2039).At(16, 14), Monster(2037).At(14, 11), Monster(2038).At(12, 14),
                    Monster(2036).At(9, 9), Monster(2039).At(8, 15), Monster(2037).At(8, 12), Monster(2038).At(4, 14))
                .Objective()
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .OpenDoor(heroesOut)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dialog(9565));

        var (lastFightOut, _) = lastFight.Connect(new(20, 1), antechamber, new(12, 30), backLocked: false);
        lastFight.Spawn(
                Monster(2039).At(8, 19), Monster(2039).At(14, 27), Monster(2039).At(3, 14), Monster(2039).At(25, 17),
                Monster(2038).At(15, 24), Monster(2038).At(5, 21), Monster(2038).At(13, 11), Monster(2038).At(17, 10),
                Monster(2037).At(24, 22), Monster(2037).At(7, 18), Monster(2037).At(16, 19), Monster(2037).At(13, 27),
                Monster(2036).At(12, 21), Monster(2036).At(20, 26))
            .OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .OpenDoor(lastFightOut)
                .Say(Game18NConstString.QuickMissionComplete)
                .Dialog(9566));

        antechamber.Connect(new(1, 13), lair, new(28, 21), locked: false, backLocked: true);

        lair.ClearedAfter(1, 2035)
            .OnEnter(r => r.Dialog(9567))
            .OnDialogClosed(9567, r => r
                .Spawn(
                    Monster(2035).At(8, 16),
                    Monster(2039).At(14, 22), Monster(2039).At(14, 19), Monster(2036).At(12, 21), Monster(2036).At(12, 16),
                    Monster(2038).At(8, 25), Monster(2038).At(8, 19), Monster(2037).At(5, 22), Monster(2037).At(5, 17),
                    Monster(2037).At(5, 8))
                .Objective()
                .Say(Game18NConstString.NewGoal))
            .OnKills(3, r =>
            {
                // Achilles falling among the first three kills ends the room before his reinforcements.
                if (r.Killed != 2035 && !r.WasCleared(lair))
                {
                    r.Spawn(
                        Monster(2037).At(5, 11), Monster(2037).At(5, 14), Monster(2038).At(8, 6), Monster(2038).At(8, 9),
                        Monster(2036).At(12, 8), Monster(2036).At(12, 12), Monster(2039).At(14, 10), Monster(2039).At(14, 14));
                }
            })
            .OnCleared(r => r
                .Dismiss()
                .Dialog(9568)
                .Say(Game18NConstString.NewGoal))
            .OnDialogClosed(9568, r => r.Succeed());
    }
}

return new TimeSpace668();
