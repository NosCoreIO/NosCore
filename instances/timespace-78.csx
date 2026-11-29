// Time-space 78 (TS 80, "La résurrection du roi"), laid out from four tries of an official EU trace (2026-11-29):
// three ran out of time in the last two rooms (score 1), the fourth cleared all twelve rooms (Perfect stamps 111).
// Unknowns:
// - The mission window has a talk counter from the start (0/1), shown as 1/1 from the fight that follows the first
//   room's talk (7165). The talk goal needs ObjectiveKind.Conversation, which is not on master yet; the script does
//   not set it.
// - The mission window shows the protect-an-NPC flag. The 460s and 464s fight beside the party, but none of them
//   fell, so whether one falling fails the run is not shown; they are allies only.
// - The bonus mark (effect 826) sits on the monster the trace first showed it on.
public class TimeSpace78 : TimeSpaceScript
{
    public TimeSpace78() : base(78, "La résurrection du roi")
    {
        Levels(80, 99);
        Start(12, 17);
        Requires(1012, 10);
        Lives(3);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(1200));
        Special(1316, 1);
        GoldPerKill(288);
        Reputation(2000);

        var entrance = Room(4676, 5, 11);
        var camp = Room(4676, 5, 10);
        var firstFight = Room(4676, 5, 9);
        var secondFight = Room(4676, 5, 8);
        var firstBattle = Room(4676, 6, 8);
        var crossing = Room(4676, 7, 8);
        var secondBattle = Room(4676, 8, 8);
        var thirdBattle = Room(4676, 8, 9);
        var fourthBattle = Room(4676, 8, 10);
        var fifthBattle = Room(4677, 7, 10);
        var sixthBattle = Room(4677, 6, 10);
        var lastRoom = Room(4677, 6, 9);

        entrance.Portal(new(26, 7), camp, new(26, 34), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        camp.Portal(new(26, 7), firstFight, new(26, 34), locked: false);
        camp.Portal(new(26, 34), entrance, new(26, 7), locked: false);
        camp.Spawn(Npc(460).At(27, 25).Ally(), Npc(464).At(24, 25).Ally());
        camp.OnEnter(r => r.Dialog(7165).Say(Game18NConstString.NewGoal));

        // The first two fights talk as they are entered and send their monsters as the talk is closed.
        var firstFightDoors = new[]
        {
            firstFight.Portal(new(26, 7), secondFight, new(26, 34)),
            firstFight.Portal(new(26, 34), camp, new(26, 7))
        };
        firstFight.Spawn(Npc(460).At(27, 25).Ally(), Npc(464).At(24, 25).Ally());
        firstFight.OnEnter(r => r.Dialog(7166))
            .OnDialogClosed(7166, r => r
                .Spawn(
                    Monster(477).At(24, 17),
                    Monster(485).At(19, 20),
                    Monster(485).At(16, 24).Bonus().OnDeath(r => r.Spawn(
                        Monster(485).At(32, 18),
                        Monster(485).At(38, 21).OnDeath(r => r.Spawn(
                            Monster(486).At(13, 14).OnDeath(r => r.Spawn(
                                Monster(486).At(12, 21),
                                Monster(486).At(20, 14),
                                Monster(486).At(30, 12),
                                Monster(486).At(41, 17))),
                            Monster(486).At(23, 11).OnDeath(r => r.Spawn(Monster(486).At(38, 15))))))))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Unlock(firstFightDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var secondFightDoors = new[]
        {
            secondFight.Portal(new(43, 16), firstBattle, new(9, 16)),
            secondFight.Portal(new(26, 34), firstFight, new(26, 7))
        };
        secondFight.Spawn(Npc(460).At(28, 20).Ally());
        secondFight.OnEnter(r => r.Dialog(7167))
            .OnDialogClosed(7167, r => r
                .Spawn(
                    Monster(485).At(32, 19).OnDeath(r => r.Spawn(
                        Monster(486).At(13, 14),
                        Monster(486).At(20, 13).OnDeath(r => r.Spawn(
                            Monster(486).At(33, 13).OnDeath(r => r.Spawn(
                                Monster(486).At(15, 21),
                                Monster(486).At(22, 25),
                                Monster(486).At(37, 22))))))),
                    Monster(477).At(24, 18).Bonus(),
                    Monster(485).At(20, 18))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Unlock(secondFightDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        // The battles ask to defeat the opponents from the start; clearing one opens both its doors and talks.
        var firstBattleDoors = new[]
        {
            firstBattle.Portal(new(43, 16), crossing, new(9, 16)),
            firstBattle.Portal(new(9, 16), secondFight, new(43, 16))
        };
        firstBattle.Spawn(Npc(460).At(28, 20).Ally());
        firstBattle.Spawn(
            Monster(486).At(32, 13).OnDeath(r => r.Spawn(
                Monster(486).At(22, 13).OnDeath(r => r.Spawn(Monster(486).At(19, 24), Monster(486).At(28, 27))))),
            Monster(486).At(13, 16).Bonus().OnDeath(r => r.Spawn(
                Monster(486).At(23, 17).OnDeath(r => r.Spawn(Monster(486).At(37, 20))))));
        firstBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .Unlock(firstBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7168));

        crossing.Portal(new(43, 16), secondBattle, new(9, 16), locked: false);
        crossing.Portal(new(9, 16), firstBattle, new(43, 16), locked: false);
        crossing.OnEnter(r => r.Dialog(7169).Say(Game18NConstString.NewGoal));

        var secondBattleDoors = new[]
        {
            secondBattle.Portal(new(26, 34), thirdBattle, new(26, 7)),
            secondBattle.Portal(new(9, 16), crossing, new(43, 16))
        };
        secondBattle.Spawn(
            Monster(483).At(37, 14).Bonus(),
            Monster(483).At(36, 21).OnDeath(r => r.Spawn(
                Monster(483).At(16, 15),
                Monster(483).At(19, 24),
                Monster(483).At(27, 11).OnDeath(r => r.Spawn(
                    Monster(486).At(22, 17),
                    Monster(486).At(34, 20).OnDeath(r => r.Spawn(Monster(486).At(29, 17))))))),
            Monster(483).At(31, 26),
            Monster(483).At(24, 26));
        secondBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .Unlock(secondBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7170));

        var thirdBattleDoors = new[]
        {
            thirdBattle.Portal(new(26, 7), secondBattle, new(26, 34)),
            thirdBattle.Portal(new(26, 34), fourthBattle, new(26, 7))
        };
        thirdBattle.Spawn(
            Monster(483).At(36, 19).Bonus().OnDeath(r => r.Spawn(
                Monster(486).At(20, 14).OnDeath(r => r.Spawn(Monster(486).At(36, 23))))),
            Monster(485).At(27, 25),
            Monster(483).At(27, 17).OnDeath(r => r.Spawn(Monster(486).At(17, 19))),
            Monster(485).At(27, 14),
            Monster(483).At(26, 23).OnDeath(r => r.Spawn(Monster(485).At(37, 18))));
        thirdBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .Unlock(thirdBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7171));

        var fourthBattleDoors = new[]
        {
            fourthBattle.Portal(new(26, 7), thirdBattle, new(26, 34)),
            fourthBattle.Portal(new(9, 16), fifthBattle, new(48, 18))
        };
        fourthBattle.Spawn(
            Monster(485).At(34, 20),
            Monster(485).At(32, 14),
            Monster(485).At(29, 25).OnDeath(r => r.Spawn(
                Monster(485).At(16, 18),
                Monster(485).At(22, 13).OnDeath(r => r.Spawn(
                    Monster(486).At(20, 18),
                    Monster(486).At(25, 23),
                    Monster(486).At(28, 18))))),
            Monster(486).At(23, 27),
            Monster(485).At(17, 24).Bonus());
        fourthBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .Unlock(fourthBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7172));

        var fifthBattleDoors = new[]
        {
            fifthBattle.Portal(new(48, 18), fourthBattle, new(9, 16)),
            fifthBattle.Portal(new(6, 18), sixthBattle, new(48, 18))
        };
        fifthBattle.Spawn(
            Monster(485).At(34, 13),
            Monster(485).At(20, 14).Bonus().OnDeath(r => r.Spawn(
                Monster(485).At(13, 17).OnDeath(r => r.Spawn(Monster(486).At(28, 21))),
                Monster(485).At(21, 23).OnDeath(r => r.Spawn(
                    Monster(485).At(29, 28).OnDeath(r => r.Spawn(Monster(486).At(29, 16))),
                    Monster(485).At(34, 22).OnDeath(r => r.Spawn(
                        Monster(486).At(20, 31),
                        Monster(486).At(24, 16),
                        Monster(486).At(37, 29),
                        Monster(485).At(43, 17))))))));
        fifthBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .Unlock(fifthBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7173));

        var sixthBattleDoors = new[]
        {
            sixthBattle.Portal(new(48, 18), fifthBattle, new(6, 18)),
            sixthBattle.Portal(new(24, 4), lastRoom, new(24, 33))
        };
        sixthBattle.Spawn(
            Monster(485).At(42, 17),
            Monster(485).At(29, 16).OnDeath(r => r.Spawn(
                Monster(485).At(23, 22).OnDeath(r => r.Spawn(
                    Monster(486).At(16, 19),
                    Monster(486).At(23, 29).OnDeath(r => r.Spawn(
                        Monster(486).At(22, 11),
                        Monster(486).At(35, 12),
                        Monster(486).At(36, 31))),
                    Monster(486).At(25, 17))),
                Monster(485).At(33, 24))),
            Monster(485).At(15, 15).Bonus());
        sixthBattle.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .Unlock(sixthBattleDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7174));

        // The last fight talks first; clearing it opens the exit and talks again.
        var lastRoomDoor = lastRoom.Portal(new(24, 33), sixthBattle, new(24, 4));
        var exit = lastRoom.Exit(new(48, 18));
        lastRoom.OnEnter(r => r.Dialog(7175))
            .OnDialogClosed(7175, r => r
                .Spawn(
                    Monster(485).At(27, 17).Bonus(),
                    Monster(485).At(20, 17),
                    Monster(485).At(14, 18).OnDeath(r => r.Spawn(
                        Monster(486).At(20, 10),
                        Monster(485).At(34, 17).OnDeath(r => r.Spawn(
                            Monster(486).At(10, 14).OnDeath(r => r.Spawn(Monster(486).At(26, 26))),
                            Monster(486).At(28, 9).OnDeath(r => r.Spawn(
                                Monster(486).At(36, 9).OnDeath(r => r.Spawn(
                                    Monster(486).At(17, 27),
                                    Monster(486).At(27, 22),
                                    Monster(486).At(38, 28),
                                    Monster(486).At(43, 13))))))),
                        Monster(485).At(41, 18))))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS)
                .Say(Game18NConstString.NewGoal))
            .OnCleared(r => r
                .Unlock(lastRoomDoor)
                .Unlock(exit)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7176))
            .OnDialogClosed(7176, r => r.Say(Game18NConstString.NewGoal));
    }
}

return new TimeSpace78();
