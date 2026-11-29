// Time-space 75 (TS 77, "L'explosion"), laid out from an official EU trace (2026-11-29): one full clear of its
// ten rooms (Perfect stamps 111), and a second entry left again from the first room 32 s in.
// Unknowns:
// - The mission window shows the protect-an-NPC flag. The 460s and 464s of the fight rooms fight beside the party,
//   but none of them fell, so whether one falling fails the run is not shown; they are allies only.
// - The bonus mark (effect 826) sits on the monster the trace first showed it on.
public class TimeSpace75 : TimeSpaceScript
{
    public TimeSpace75() : base(75, "L'explosion")
    {
        Levels(77, 99);
        Start(21, 16);
        Requires(1012, 9);
        Lives(3);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(1800));
        Draw(1012, 5);
        Draw(1013, 3);
        Draw(2231, 2);
        // The trace pays 261.8 a kill (3.4 per level); GoldPerKill takes whole gold.
        GoldPerKill(262);
        Reputation(770);

        var entrance = Room(4653, 5, 11);
        var path = Room(4653, 5, 10);
        var meeting = Room(4675, 5, 9);
        var firstFight = Room(4675, 5, 8);
        var secondFight = Room(4675, 5, 7);
        var thirdFight = Room(4675, 5, 6);
        var fourthFight = Room(4675, 5, 5);
        var fifthFight = Room(4675, 5, 4);
        var crossing = Room(4675, 5, 3);
        var lastRoom = Room(4676, 5, 2);

        entrance.Portal(new(22, 4), path, new(22, 38), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        path.Portal(new(22, 4), meeting, new(57, 59), locked: false);
        path.Portal(new(22, 38), entrance, new(22, 4), locked: false);

        meeting.Portal(new(45, 34), firstFight, new(57, 59), locked: false);
        meeting.Portal(new(57, 59), path, new(22, 4), locked: false);
        meeting.Spawn(Npc(460).At(51, 53).Ally());
        meeting.OnEnter(r => r.After(TimeSpan.FromSeconds(1), r => r.Dialog(7148)));

        // Each fight room talks as it is entered, sends its monsters as the talk is closed and opens both its
        // doors once they have all fallen.
        var firstFightDoors = new[]
        {
            firstFight.Portal(new(45, 34), secondFight, new(57, 59)),
            firstFight.Portal(new(57, 59), meeting, new(45, 34))
        };
        firstFight.Spawn(Npc(460).At(51, 53).Ally());
        firstFight.OnEnter(r => r.Dialog(7149))
            .OnDialogClosed(7149, r => r
                .Spawn(
                    Monster(485).At(54, 47).OnDeath(r => r.Spawn(
                        Monster(477).At(48, 45),
                        Monster(477).At(42, 54).OnDeath(r => r.Spawn(
                            Monster(485).At(46, 34),
                            Monster(485).At(44, 36))))),
                    Monster(485).At(47, 46),
                    Monster(477).At(44, 28).Bonus())
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(firstFightDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var secondFightDoors = new[]
        {
            secondFight.Portal(new(45, 34), thirdFight, new(57, 59)),
            secondFight.Portal(new(57, 59), firstFight, new(45, 34))
        };
        secondFight.Spawn(Npc(460).At(51, 53).Ally());
        secondFight.OnEnter(r => r.Dialog(7150))
            .OnDialogClosed(7150, r => r
                .Spawn(
                    Monster(477).At(53, 51).Bonus(),
                    Monster(477).At(51, 48).OnDeath(r => r.Spawn(
                        Monster(477).At(44, 31),
                        Monster(477).At(51, 44).OnDeath(r => r.Spawn(
                            Monster(485).At(45, 51),
                            Monster(485).At(53, 42),
                            Monster(485).At(51, 44))),
                        Monster(477).At(54, 51))))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(secondFightDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var thirdFightDoors = new[]
        {
            thirdFight.Portal(new(45, 34), fourthFight, new(57, 59)),
            thirdFight.Portal(new(57, 59), secondFight, new(45, 34))
        };
        thirdFight.Spawn(Npc(460).At(51, 53).Ally());
        thirdFight.OnEnter(r => r.Dialog(7151))
            .OnDialogClosed(7151, r => r
                .Spawn(
                    Monster(477).At(53, 50).OnDeath(r => r.Spawn(
                        Monster(477).At(58, 43),
                        Monster(477).At(55, 52),
                        Monster(477).At(53, 42).OnDeath(r => r.Spawn(
                            Monster(477).At(58, 48),
                            Monster(477).At(39, 35),
                            Monster(477).At(48, 46).OnDeath(r => r.Spawn(Monster(485).At(49, 48).Count(2))))))),
                    Monster(477).At(50, 46).Bonus())
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(thirdFightDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        var fourthFightDoors = new[]
        {
            fourthFight.Portal(new(45, 34), fifthFight, new(57, 59)),
            fourthFight.Portal(new(57, 59), thirdFight, new(45, 34))
        };
        fourthFight.Spawn(Npc(464).At(52, 53).Ally(), Npc(460).At(51, 53).Ally());
        fourthFight.OnEnter(r => r.Dialog(7152))
            .OnDialogClosed(7152, r => r
                .Spawn(
                    Monster(477).At(50, 45).OnDeath(r => r.Spawn(
                        Monster(485).At(54, 48).OnDeath(r => r.Spawn(
                            Monster(485).At(48, 48).OnDeath(r => r.Spawn(Monster(485).At(50, 49).Count(2))),
                            Monster(485).At(48, 48))))),
                    Monster(477).At(43, 33),
                    Monster(477).At(56, 46).Bonus())
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(fourthFightDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Say(Game18NConstString.QuickMissionComplete));

        // The last two fights ask to defeat the opponents, and talk again instead of calling the mission complete.
        var fifthFightDoors = new[]
        {
            fifthFight.Portal(new(45, 34), crossing, new(57, 59)),
            fifthFight.Portal(new(57, 59), fourthFight, new(45, 34))
        };
        fifthFight.Spawn(Npc(460).At(51, 53).Ally(), Npc(464).At(49, 51).Ally());
        fifthFight.OnEnter(r => r.Dialog(7153))
            .OnDialogClosed(7153, r => r
                .Spawn(
                    Monster(477).At(54, 46).Bonus(),
                    Monster(477).At(50, 46).OnDeath(r => r.Spawn(
                        Monster(477).At(56, 49).OnDeath(r => r.Spawn(
                            Monster(485).At(48, 34).OnDeath(r => r.Spawn(Monster(485).At(57, 55))),
                            Monster(485).At(53, 43).OnDeath(r => r.Spawn(
                                Monster(485).At(44, 38),
                                Monster(485).At(46, 55),
                                Monster(485).At(53, 50))))))),
                    Monster(477).At(45, 50))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .Unlock(fifthFightDoors)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7154));

        crossing.Portal(new(45, 34), lastRoom, new(26, 34), locked: false);
        crossing.Portal(new(57, 59), fifthFight, new(45, 34), locked: false);
        crossing.OnEnter(r => r.Dialog(7155));

        var lastRoomDoor = lastRoom.Portal(new(26, 34), crossing, new(45, 34));
        var exit = lastRoom.Exit(new(26, 7));
        lastRoom.OnEnter(r => r.Dialog(7156))
            .OnDialogClosed(7156, r => r
                .Spawn(
                    Monster(477).At(29, 16),
                    Monster(477).At(23, 16),
                    Monster(477).At(17, 14).Bonus().OnDeath(r => r.Spawn(
                        Monster(485).At(13, 12).OnDeath(r => r.Spawn(
                            Monster(485).At(30, 12),
                            Monster(485).At(37, 13).OnDeath(r => r.Spawn(
                                Monster(485).At(18, 20),
                                Monster(485).At(24, 26),
                                Monster(486).At(25, 12),
                                Monster(485).At(27, 22),
                                Monster(485).At(33, 25),
                                Monster(485).At(36, 18))))),
                        Monster(485).At(18, 11))))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .Unlock(lastRoomDoor)
                .Unlock(exit)
                .Say(Game18NConstString.ADoorHasOpened)
                .Dialog(7157));
        exit.OnReached(r => r.Dialog(7158));
    }
}

return new TimeSpace75();
