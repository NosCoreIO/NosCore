// Time-space 77 (TS 79, "Seli-Lusha"), laid out from a packet trace: one full clear of its seven
// rooms (Perfect stamps 111).
// Unknowns:
// - The mission window shows the protect-an-NPC flag. The 460s and 464s fight beside the party, but none of them
//   fell, so whether one falling fails the run is not shown; they are allies only.
// - The bonus mark (effect 826) sits on the monster the trace first showed it on.
public class TimeSpace77 : TimeSpaceScript
{
    public TimeSpace77() : base(77, LanguageKey.TIMESPACE_77_TITLE)
    {
        Levels(79, 99);
        MonsterLevel(477, 75);
        MonsterLevel(485, 77);
        Start(17, 15);
        Requires(1012, 10);
        Lives(2);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(1200));
        Draw(1012, 5);
        Draw(1013, 3);
        Draw(2261, 2);
        Special(1314, 1);
        GoldPerKill(268.6m);
        Reputation(790);

        var entrance = Room(4653, 5, 11);
        var camp = Room(4653, 5, 10);
        var firstFight = Room(4653, 5, 9);
        var secondFight = Room(4653, 5, 8);
        var path = Room(4653, 5, 7);
        var thirdFight = Room(4653, 5, 6);
        var lastRoom = Room(4675, 5, 5);

        entrance.Connect(new(22, 4), camp, new(22, 38), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        camp.Portal(new(22, 4), firstFight, new(22, 38), locked: false);
        camp.Spawn(Npc(464).At(21, 31).Ally(), Npc(460).At(17, 33).Ally());

        // Each fight room talks as it is entered, sends its monsters as the talk is closed and opens both its doors
        // once they have all fallen.
        var firstFightDoors = new[]
        {
            firstFight.Portal(new(22, 4), secondFight, new(22, 38)),
            firstFight.Portal(new(22, 38), camp, new(22, 4))
        };
        firstFight.Spawn(Npc(464).At(21, 30).Ally(), Npc(460).At(17, 31).Ally());
        firstFight.OnEnter(r => r.Dialog(7160))
            .OnDialogClosed(7160, r => r
                .Spawn(Monster(477).At(20, 23), Monster(485).At(12, 20))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(firstFightDoors)
                .Say(Game18NConstString.QuickMissionComplete));
        firstFight.OnKills(2, r => r.Spawn(Monster(485).At(20, 18), Monster(485).At(28, 19), Monster(485).At(31, 22)))
            .OnKills(4, r => r.Spawn(Monster(485).At(14, 14).Level(75), Monster(485).At(20, 8).Level(75), Monster(485).At(25, 14).Level(75)));

        var secondFightDoors = new[]
        {
            secondFight.Portal(new(22, 4), path, new(22, 38)),
            secondFight.Portal(new(22, 38), firstFight, new(22, 4))
        };
        secondFight.Spawn(Npc(464).At(21, 30).Ally(), Npc(460).At(17, 31).Ally());
        secondFight.OnEnter(r => r.Dialog(7161))
            .OnDialogClosed(7161, r => r
                .Spawn(
                    Monster(477).At(21, 22),
                    Monster(485).At(16, 16),
                    Monster(485).At(12, 17))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(secondFightDoors)
                .Say(Game18NConstString.QuickMissionComplete));
        secondFight.OnKills(3, r => r.Spawn(Monster(486).At(18, 11).Level(80), Monster(485).At(27, 16)))
            .OnKills(4, r => r.Spawn(Monster(485).At(29, 18)))
            .OnKills(5, r => r.Spawn(Monster(485).At(12, 8).Level(75), Monster(486).At(22, 11).Level(80), Monster(485).At(29, 11).Level(75)))
            .OnKills(6, r => r.Spawn(Monster(485).At(21, 6).Level(75)));

        path.Portal(new(22, 4), thirdFight, new(22, 38), locked: false);
        path.Portal(new(22, 38), secondFight, new(22, 4), locked: false);
        path.Spawn(Npc(464).At(21, 26).Ally(), Npc(460).At(16, 27).Ally());
        path.Spawn(
            Monster(485).At(29, 20),
            Monster(485).At(21, 19),
            Monster(485).At(14, 21));
        path.OnKills(1, r => r.Spawn(Monster(486).At(25, 15).Level(80)))
            .OnKills(4, r => r.Spawn(Monster(486).At(18, 15).Level(80)))
            .OnKills(5, r => r.Spawn(Monster(486).At(16, 9), Monster(486).At(30, 14)))
            .OnKills(6, r => r.Spawn(Monster(486).At(10, 16), Monster(486).At(23, 8)));

        var thirdFightDoors = new[]
        {
            thirdFight.Portal(new(22, 4), lastRoom, new(57, 59)),
            thirdFight.Portal(new(22, 38), path, new(22, 4))
        };
        thirdFight.Spawn(Npc(464).At(21, 30).Ally(), Npc(460).At(17, 31).Ally());
        thirdFight.OnEnter(r => r.Dialog(7162))
            .OnDialogClosed(7162, r => r
                .Spawn(
                    Monster(477).At(22, 20),
                    Monster(485).At(17, 14),
                    Monster(485).At(11, 17))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_ENEMIES))
            .OnCleared(r => r
                .Unlock(thirdFightDoors)
                .Say(Game18NConstString.QuickMissionComplete));
        thirdFight.OnKills(3, r => r.Spawn(Monster(485).At(28, 15), Monster(485).At(31, 18)))
            .OnKills(4, r => r.Spawn(Monster(485).At(12, 26)))
            .OnKills(5, r => r.Spawn(Monster(485).At(32, 27)))
            .OnKills(6, r => r.Spawn(Monster(486).At(17, 20).Level(80)))
            .OnKills(7, r => r.Spawn(Monster(486).At(13, 11), Monster(486).At(21, 9), Monster(486).At(30, 11)))
            .OnKills(8, r => r.Spawn(Monster(486).At(27, 20).Level(80)));

        // The last fight asks to defeat the opponents; clearing it opens the exit and talks instead of calling the
        // mission complete.
        var lastRoomDoor = lastRoom.Portal(new(57, 59), thirdFight, new(22, 4));
        var exit = lastRoom.Exit(new(45, 34));
        lastRoom.Spawn(Npc(464).At(43, 31).Ally(), Npc(460).At(51, 36).Ally());
        lastRoom.OnEnter(r => r.Dialog(7163))
            .OnDialogClosed(7163, r => r
                .Spawn(
                    Monster(477).At(51, 45),
                    Monster(485).At(47, 44),
                    Monster(485).At(45, 49))
                .Objective(LanguageKey.TIMESPACE_GOAL_KILL_ALL_OPPONENTS))
            .OnCleared(r => r
                .Unlock(lastRoomDoor)
                .Unlock(exit)
                .Dialog(7164));
        lastRoom.OnKills(3, r => r.Spawn(Monster(485).At(53, 42), Monster(485).At(57, 48)))
            .OnKills(5, r => r.Spawn(Monster(486).At(49, 35).Level(80), Monster(485).At(59, 43)))
            .OnKills(7, r => r.Spawn(Monster(486).At(41, 36).Level(80), Monster(486).At(44, 39).Level(80)))
            .OnKills(9, r => r.Spawn(Monster(486).At(45, 32).Level(80), Monster(486).At(48, 47).Level(80)))
            .OnKills(11, r => r.Spawn(
                Monster(486).At(43, 31),
                Monster(486).At(45, 36),
                Monster(486).At(48, 40).Level(80),
                Monster(486).At(55, 45).Level(80)));
    }
}

return new TimeSpace77();
