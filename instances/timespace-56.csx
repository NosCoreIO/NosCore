public class TimeSpace56 : TimeSpaceScript
{
    public TimeSpace56() : base(56, LanguageKey.TIMESPACE_56_TITLE)
    {
        Levels(61, 99);
        MonsterLevel(147, 57);
        MonsterLevel(150, 57);
        MonsterLevel(315, 60);
        MonsterLevel(316, 63);
        Start(9, 11);
        Requires(1012, 6);
        Lives(3);
        Clock(TimeSpan.FromSeconds(600));
        Special(228, 1);
        Reward(1031, 1);
        Reward(1087, 1);
        Reputation(915);

        var entrance = Room(4814, 0, 3);
        var camp = Room(4805, 1, 3);
        var firstPatrol = Room(4805, 2, 3);
        var cellBlock = Room(2100, 3, 3);
        var secondPatrol = Room(4811, 3, 4);
        var thirdPatrol = Room(4805, 4, 4);
        var siege = Room(2100, 5, 4);
        var fourthPatrol = Room(4810, 5, 5);
        var ambush = Room(4805, 4, 5);
        var firstRaid = Room(2100, 3, 5);
        var infirmary = Room(4807, 3, 6);
        var secondRaid = Room(2100, 3, 7);
        var fifthPatrol = Room(4806, 4, 7);
        var sixthPatrol = Room(4809, 5, 7);
        var hideout = Room(4807, 5, 8);

        entrance.Connect(new(29, 14), camp, new(1, 14), locked: false);
        entrance.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        camp.Connect(new(28, 14), firstPatrol, new(1, 14), locked: false);

        var (cellBlockToFirstPatrol, _) = cellBlock.Connect(new(9, 36), firstPatrol, new(28, 14), backLocked: false);
        var (cellBlockToSecondPatrol, _) = cellBlock.Connect(new(32, 59), secondPatrol, new(15, 0), backLocked: false);
        secondPatrol.Connect(new(29, 14), thirdPatrol, new(1, 14), locked: false);

        var (siegeToThirdPatrol, _) = siege.Connect(new(9, 36), thirdPatrol, new(28, 14), backLocked: false);
        var (siegeToFourthPatrol, _) = siege.Connect(new(32, 59), fourthPatrol, new(15, 0), backLocked: false);

        var (ambushToFourthPatrol, _) = ambush.Connect(new(28, 14), fourthPatrol, new(1, 14), backLocked: false);
        var (ambushToFirstRaid, firstRaidToAmbush) = ambush.Connect(new(1, 14), firstRaid, new(58, 37));

        var (firstRaidToInfirmary, _) = firstRaid.Connect(new(32, 59), infirmary, new(15, 0), backLocked: false);

        var (secondRaidToInfirmary, _) = secondRaid.Connect(new(34, 11), infirmary, new(15, 28), backLocked: false);
        var (secondRaidToFifthPatrol, _) = secondRaid.Connect(new(58, 37), fifthPatrol, new(1, 14), backLocked: false);
        fifthPatrol.Connect(new(29, 14), sixthPatrol, new(1, 14), locked: false);
        sixthPatrol.Connect(new(15, 28), hideout, new(15, 0), locked: false);

        camp.Spawn(Npc(117).At(12, 17))
            .OnEnter(r => r.Dialog(6281));

        Patrol(firstPatrol, Monster(236).At(18, 18).Bonus(), Monster(236).At(15, 7));

        cellBlock.OnEnter(r => r.Dialog(6282))
            .OnDialogClosed(6282, r => r.Spawn(
                Monster(325).At(45, 33),
                Monster(325).At(44, 27),
                Monster(122).At(37, 43),
                Monster(122).At(37, 27).Bonus(),
                Monster(122).At(35, 40),
                Monster(122).At(35, 34),
                Monster(326).At(43, 34),
                Monster(315).At(39, 34)))
            .OnKills(2, r => r.Spawn(Monster(122).At(33, 21), Monster(122).At(37, 16)))
            .OnKills(3, r => r.Spawn(Monster(325).At(46, 39)))
            .OnKills(4, r => r.Spawn(Monster(122).At(28, 40), Monster(122).At(29, 28)))
            .OnKills(5, r => r.Spawn(Monster(122).At(35, 53)))
            .OnKills(6, r => r.Spawn(Monster(325).At(45, 44)))
            .OnKills(7, r => r.Spawn(Monster(122).At(30, 46)))
            .OnCleared(r => r
                .OpenDoor(cellBlockToFirstPatrol, cellBlockToSecondPatrol)
                .AddTime(TimeSpan.FromSeconds(100))
                .Dialog(6283));

        Patrol(secondPatrol, Monster(236).At(17, 19), Monster(236).At(18, 10).Bonus());
        Patrol(thirdPatrol, Monster(236).At(15, 16).Bonus(), Monster(236).At(12, 6));

        siege.OnEnter(r => r
                .StartRoomClock(TimeSpan.FromSeconds(180))
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(
                    Monster(147).At(25, 49), Monster(147).At(19, 41), Monster(147).At(47, 39),
                    Monster(150).At(46, 58), Monster(150).At(24, 45),
                    Monster(153).At(37, 51), Monster(153).At(10, 39))
                .After(TimeSpan.FromSeconds(30), w => w
                    .Say(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(147).At(57, 21), Monster(147).At(12, 42), Monster(147).At(21, 35),
                        Monster(150).At(18, 41), Monster(150).At(43, 18),
                        Monster(153).At(57, 29), Monster(153).At(10, 25)))
                .After(TimeSpan.FromSeconds(60), w => w
                    .Say(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(147).At(20, 46), Monster(147).At(35, 33), Monster(147).At(10, 20),
                        Monster(150).At(25, 21), Monster(150).At(17, 35),
                        Monster(153).At(26, 52), Monster(153).At(51, 41)))
                .After(TimeSpan.FromSeconds(90), w => w
                    .Say(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(147).At(54, 18), Monster(147).At(41, 27), Monster(147).At(33, 39),
                        Monster(150).At(48, 54), Monster(150).At(51, 56),
                        Monster(153).At(12, 49), Monster(153).At(44, 16)))
                .After(TimeSpan.FromSeconds(120), w => w
                    .Say(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(147).At(47, 14), Monster(147).At(11, 24), Monster(147).At(33, 27),
                        Monster(150).At(44, 28), Monster(150).At(17, 58),
                        Monster(153).At(10, 58), Monster(153).At(35, 55)))
                .After(TimeSpan.FromSeconds(150), w => w
                    .Say(Game18NConstString.EnemiesReinforcements)
                    .Spawn(
                        Monster(147).At(48, 21), Monster(147).At(33, 15), Monster(147).At(27, 32),
                        Monster(150).At(39, 50), Monster(150).At(27, 12),
                        Monster(153).At(24, 21), Monster(153).At(55, 55))))
            .OnClockOut(r => r
                .OpenDoor(siegeToThirdPatrol, siegeToFourthPatrol)
                .Dialog(6284));

        Patrol(fourthPatrol, Monster(236).At(23, 19), Monster(236).At(16, 3).Bonus());

        ambush.OnEnter(r => r.Dialog(6285))
            .OnDialogClosed(6285, r => r.Spawn(
                Monster(147).At(11, 10),
                Monster(147).At(10, 17).Bonus(),
                Monster(147).At(9, 13),
                Monster(316).At(12, 13)))
            .OnCleared(r => r
                .OpenDoor(ambushToFourthPatrol, ambushToFirstRaid)
                .Dialog(6286));

        Raid(firstRaid, Monster(150).At(33, 46), Monster(153).At(26, 49).Bonus());
        firstRaid.OnCleared(r => r
            .OpenDoor(firstRaidToAmbush, firstRaidToInfirmary)
            .AddTime(TimeSpan.FromSeconds(100))
            .Say(Game18NConstString.QuickMissionComplete));

        infirmary.Spawn(Npc(117).At(12, 14))
            .OnEnter(r => r.Say(LanguageKey.TIMESPACE_INJURED_KOVOLTS).Dialog(6287));

        Raid(secondRaid, Monster(150).At(33, 46).Bonus(), Monster(153).At(26, 49));
        secondRaid
            .OnKills(4, r => r.Spawn(Monster(147).At(43, 18)))
            .OnKills(5, r => r.Spawn(Monster(147).At(39, 20)))
            .OnKills(7, r => r.Spawn(Monster(147).At(37, 25), Monster(147).At(37, 31)))
            .OnKills(10, r => r.Spawn(Monster(147).At(38, 39), Monster(147).At(39, 46)))
            .OnKills(11, r => r.Spawn(Monster(147).At(44, 54)))
            .OnKills(12, r => r.Spawn(Monster(147).At(40, 50)))
            .OnCleared(r => r
                .OpenDoor(secondRaidToInfirmary, secondRaidToFifthPatrol)
                .Say(Game18NConstString.QuickMissionComplete));

        Patrol(fifthPatrol, Monster(236).At(24, 24).Bonus(), Monster(236).At(13, 18));
        Patrol(sixthPatrol, Monster(236).At(16, 25).Bonus(), Monster(236).At(14, 12));

        hideout.Spawn(Npc(335).At(13, 17), Npc(307).At(11, 15))
            .OnEnter(r => r.Say(LanguageKey.TIMESPACE_KORRKOAREN_HAS_FALLEN).Dialog(6288));
        hideout.Exit(new(15, 28), locked: false);
    }

    // Each patrol room: two guards, then one more monster for each of the first four that fall.
    private static void Patrol(IRoom room, IMonster first, IMonster second) =>
        room.Spawn(first, second)
            .OnKills(1, r => r.Spawn(Monster(245).At(13, 13)))
            .OnKills(2, r => r.Spawn(Monster(236).At(20, 14)))
            .OnKills(3, r => r.Spawn(Monster(245).At(12, 19)))
            .OnKills(4, r => r.Spawn(Monster(205).At(16, 13)));

    // The two raids on the cell block's map share their first six and the reinforcements by kill count.
    private static void Raid(IRoom room, IMonster marked150, IMonster marked153) =>
        room.Spawn(
                Monster(150).At(33, 52), marked150, Monster(150).At(33, 27),
                Monster(153).At(28, 43), marked153, Monster(153).At(21, 31))
            .OnKills(1, r => r.Spawn(Monster(150).At(33, 36)))
            .OnKills(3, r => r.Spawn(Monster(150).At(33, 19)))
            .OnKills(5, r => r.Spawn(Monster(153).At(28, 29)))
            .OnKills(7, r => r.Spawn(Monster(153).At(20, 40)))
            .OnKills(8, r => r.Spawn(Monster(153).At(30, 22)));
}

return new TimeSpace56();
