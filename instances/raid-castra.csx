// The rooms, the start point, the monsters, the levers and the portals follow a packet trace of the raid. The
// twenty-two marked DustDeaths and the six levers open the Hall of Mourning. The trace is one fast run, so only
// the levers seen to call monsters do so here, and the boss room's later waves are not known.
public class CastraRaid : InstanceScript
{
    private const int LootSpread = 10;
    private const short DarkCastra = 285;
    private const short DustDeath = 245;
    private const short LeverOff = 1135;
    private const short LeverOn = 1136;
    private const short TargetCount = 22;
    private static readonly Spot BossAt = new(21, 12);
    private static readonly Spot FieldDoor = new(173, 14);
    private static readonly Spot HallDoor = new(21, 58);

    private static readonly Spot[] Levers =
    [
        new(15, 119), new(39, 39), new(76, 29), new(78, 117), new(167, 155), new(159, 54)
    ];

    // The monsters a lever brings, by lever.
    private static readonly (int Lever, MonsterSpawn[] Called)[] LeverCalls =
    [
        (2, Pack(DustDeath, (13, 33), (17, 36), (7, 33), (11, 36), (8, 34), (9, 36), (17, 31), (31, 36), (24, 35), (26, 32), (26, 37), (30, 36), (14, 32), (24, 35), (13, 36), (21, 31), (26, 32), (8, 37), (15, 32), (8, 32), (31, 37), (19, 37), (20, 35), (7, 31), (33, 36), (8, 37), (12, 34), (32, 33), (21, 33), (28, 35))),
        (5, [
            .. Pack(259, (129, 147), (129, 155), (128, 127), (123, 145), (125, 147), (125, 143), (128, 134), (132, 132), (131, 136), (129, 135), (131, 125), (133, 144), (128, 144), (130, 140), (124, 152), (127, 126), (131, 140), (131, 127), (130, 146), (132, 128), (134, 141), (127, 150), (128, 141), (127, 150), (130, 151), (122, 152), (129, 124), (122, 131), (126, 134), (135, 136), (132, 147), (122, 155), (131, 135), (129, 151), (136, 150), (135, 139), (136, 125), (131, 134), (132, 124), (127, 150), (123, 125), (122, 156), (133, 140), (128, 145), (125, 139), (125, 152), (129, 141), (123, 158), (131, 148), (132, 133)),
            .. Pack(263, (146, 153), (152, 157), (147, 160), (150, 160), (150, 157), (145, 156), (147, 157), (145, 156), (149, 160), (148, 162), (147, 162), (144, 157), (143, 160), (147, 156), (145, 152), (147, 152), (146, 158), (145, 151), (151, 159), (151, 159), (146, 158), (150, 153), (143, 161), (149, 151), (141, 155), (143, 157), (151, 159), (142, 151), (141, 156), (151, 159))
        ]),
        (6, Pack(276, (157, 54), (160, 54), (159, 54), (160, 56), (157, 55), (157, 55), (158, 53), (157, 52), (159, 53), (160, 53)))
    ];

    private static readonly Spot[] Targets =
    [
        new(87, 164), new(82, 117), new(81, 122), new(81, 113), new(79, 124), new(79, 111), new(25, 50), new(20, 119),
        new(18, 117), new(162, 54), new(159, 56), new(159, 51), new(158, 18), new(158, 14), new(158, 10), new(156, 54),
        new(15, 116), new(138, 164), new(133, 115), new(126, 115), new(12, 117), new(10, 119)
    ];

    private static readonly ItemPile[] Loot =
    [
        new(1011, 1, 1), new(1013, 1, 1), new(1021, 1, 1), new(1093, 1, 1), new(13261, 3, 1), new(2035, 2, 1),
        new(2036, 1, 1), new(2039, 1, 1), new(2040, 1, 1), new(2044, 2, 1), new(2127, 1, 1), new(2135, 1, 1),
        new(2136, 3, 1), new(2170, 2, 1),
        .. Array.ConvertAll(
        [
            5766, 5508, 5074, 5675, 5544, 5721, 5216, 5719, 5172, 5832, 5764, 5312, 5499, 5288, 5123,
            5559, 5446, 5194, 5482, 5658, 5762, 5631, 5647, 5645, 5791, 5730, 5082, 5639, 5867, 5199
        ], gold => new ItemPile(1046, 1, gold))
    ];

    private readonly int _field;
    private readonly int _hall;

    public CastraRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(2, "raid-castra", "raid-castra")
            .WithBoss(DarkCastra)
            .ForLevels(50, 69)
            .ForTeams(5, 15)
            .Requiring(1129, 1)
            .StartingAt(15, 172)
            .WithRoom(2501, out _field, 0, 1)
            .WithRoom(2502, out _hall, 0, 0)
            .WithObjective(ObjectiveKind.KillMonster, DustDeath, TargetCount)
            .WithObjective(ObjectiveKind.UseObject, LeverOff, (short)Levers.Length)
            .WithReward(4686, 1, randomRare: true)
            .WithHelperReward(2320, 1)
            .WithReputation(1500)
            .WithRaidHudValue(25)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.StartClock(TimeSpan.FromHours(2));
        run.SpawnPortal(_field, FieldDoor, _hall, HallDoor);
        run.SpawnPortal(_hall, HallDoor, _field, FieldDoor);
        run.SetTargetLocker(_field, TargetCount);
        run.SetMonsterLocker(_hall, 1, DarkCastra);
        for (var i = 0; i < Levers.Length; i++)
        {
            run.PlaceButton(_field, i + 1, Levers[i], LeverOff, LeverOn);
        }

        run.Summon(_field, Array.ConvertAll(Targets, at => new MonsterSpawn(DustDeath, at, IsTarget: true)));
        run.Summon(_field, Pack(DustDeath, (30, 50), (25, 53), (25, 47), (20, 50)));
        run.Summon(_field, Pack(71, (20, 137), (20, 135), (20, 132), (20, 130), (20, 128), (20, 126), (20, 124), (12, 19), (11, 27), (11, 22), (10, 137), (10, 135), (10, 132), (10, 130), (10, 128), (10, 126), (10, 124), (9, 20), (8, 25), (8, 23)));
        run.Summon(_field, Pack(79, (74, 127), (70, 126), (67, 124), (65, 122), (63, 121)));
        run.Summon(_field, Pack(80, (21, 148), (20, 148), (18, 148), (16, 148), (14, 148), (12, 148), (10, 148), (8, 148)));
        run.Summon(_field, Pack(92, (18, 149), (13, 149)));
        run.Summon(_field, Pack(95, (71, 107), (71, 103), (70, 97), (70, 112), (70, 100), (66, 96), (66, 115), (62, 95), (61, 116), (57, 95), (55, 96), (55, 116), (51, 97), (51, 113), (50, 110), (49, 105), (48, 101)));
        run.Summon(_field, Pack(232, (12, 25), (12, 143), (11, 24), (11, 19), (10, 17), (10, 143), (9, 27), (8, 28), (7, 19)));
        run.Summon(_field, Pack(234, (28, 78), (26, 78), (24, 50), (23, 78), (21, 78), (17, 78), (14, 78), (12, 93), (12, 86), (12, 100), (10, 89), (10, 82), (10, 105), (9, 98), (7, 94), (7, 86), (7, 105)));
        run.Summon(_field, Pack(235, (11, 68), (11, 67), (7, 69), (7, 67)));
        run.Summon(_field, Pack(237, (82, 157), (80, 37), (79, 24), (78, 40), (78, 37), (76, 21), (74, 26), (73, 35), (72, 39), (72, 33), (70, 36), (70, 23), (69, 154), (68, 159), (62, 143), (61, 158), (58, 131), (57, 144), (57, 131), (56, 128), (55, 130), (55, 129), (54, 132), (54, 131), (54, 130), (53, 144), (53, 129), (52, 130), (52, 128), (48, 142), (127, 80), (127, 77), (125, 76), (123, 76), (121, 80), (121, 78)));
        run.Summon(_field, Pack(241, (78, 114), (77, 120), (77, 116), (76, 119), (76, 117), (76, 114), (75, 119), (75, 117), (75, 116), (75, 114), (74, 120), (74, 117), (39, 42), (39, 37), (15, 126), (11, 69), (10, 69), (10, 67), (9, 69), (9, 68), (9, 67), (8, 69), (8, 67), (7, 68)));
        run.Summon(_field, Pack(242, (73, 93), (73, 91), (73, 89), (73, 86), (73, 84), (73, 82), (73, 79), (73, 77), (73, 75), (73, 72), (73, 70)));
        run.Summon(_field, Pack(243, (58, 131), (58, 128), (57, 132), (57, 127), (55, 132), (55, 128), (53, 131), (53, 129), (53, 128), (53, 127)));
        run.Summon(_field, Pack(246, (72, 10), (70, 13), (64, 8), (52, 9), (47, 10), (39, 7)));
        run.Summon(_field, Pack(247, (147, 55), (146, 50), (146, 45), (145, 57), (144, 43), (107, 61), (105, 61), (104, 61), (102, 61)));
        run.Summon(_field, Pack(249, (120, 54), (117, 56), (117, 42), (111, 48), (106, 53), (105, 45)));
        run.Summon(_field, Pack(251, (136, 49), (126, 52), (122, 46)));
        run.Summon(_field, Pack(253, (57, 130), (56, 131), (56, 130), (56, 129), (55, 131), (55, 130), (55, 129), (54, 131), (54, 130), (54, 129), (53, 130), (115, 24), (114, 28), (113, 31), (112, 26), (109, 25), (108, 31), (107, 28), (103, 26)));
        run.Summon(_field, Pack(254, (141, 164), (140, 167), (139, 163), (138, 168), (138, 162), (136, 166), (136, 162), (135, 164)));
        run.Summon(_field, Pack(255, (79, 12), (73, 8), (66, 10), (66, 7), (60, 8), (59, 12), (54, 10), (48, 8), (45, 12), (42, 9), (34, 11), (32, 8), (29, 11), (24, 9), (20, 12), (16, 7), (11, 8)));
        run.Summon(_field, Pack(256, (18, 35), (18, 33), (16, 35)));
        run.Summon(_field, Pack(257, (132, 99), (130, 99), (128, 99), (126, 99)));
        run.Summon(_field, Pack(261, (78, 8), (75, 12), (69, 11), (55, 7), (51, 11), (39, 11), (29, 7), (22, 8), (18, 34), (17, 35), (17, 33), (16, 34), (16, 33), (15, 12), (15, 9), (129, 167), (129, 166), (129, 165), (129, 164), (129, 163), (129, 162), (128, 167), (128, 166), (128, 165), (128, 164), (128, 163), (128, 162), (127, 167), (127, 166), (127, 165), (127, 164), (127, 163), (127, 162), (9, 11)));
        run.Summon(_field, Pack(262, (131, 98), (131, 100), (130, 98), (128, 98), (127, 98), (127, 100)));
        run.Summon(_field, Pack(264, (105, 138), (105, 131), (104, 138), (104, 131), (103, 138), (103, 131), (102, 138), (102, 131), (101, 138), (101, 131)));
        run.Summon(_field, Pack(265, (99, 95), (98, 83), (97, 88), (97, 85), (96, 92), (70, 66), (57, 129), (57, 128), (56, 132), (56, 129), (55, 152), (55, 130), (55, 127), (54, 130), (54, 128), (53, 132), (41, 42), (41, 40), (41, 39), (41, 37), (129, 156), (110, 95), (110, 93), (109, 91), (107, 88), (105, 97), (102, 91), (101, 86)));
        run.Summon(_field, Pack(268, (161, 20), (161, 16), (161, 13), (160, 11), (158, 20), (157, 9), (156, 18), (156, 15), (156, 12)));
        run.Summon(_field, Pack(276, (124, 80)));
        run.Summon(_field, Pack(294, (110, 28)));

        run.Summon(_hall, new MonsterSpawn(DarkCastra, BossAt, IsBoss: true));
        run.Summon(_hall, Pack(294, (25, 15), (23, 15), (21, 15), (19, 15), (17, 15)));
        run.Summon(_hall, Pack(850, (20, 45), (17, 41)));
    }

    public override void OnRoomCleared(IInstanceRun run, int room) => OpenWhenReady(run, room);

    public override void OnButtonUsed(IInstanceRun run, int room, int button)
    {
        if (room != _field)
        {
            return;
        }

        foreach (var (lever, called) in LeverCalls)
        {
            if (lever == button)
            {
                run.Summon(_field, called);
            }
        }

        OpenWhenReady(run, room);
    }

    public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
    {
        if (vNum != DarkCastra)
        {
            return;
        }

        run.Throw(_hall, BossAt, LootSpread, Loot);
        run.Succeed();
    }

    public override void OnTimeout(IInstanceRun run) => run.Fail();

    private void OpenWhenReady(IInstanceRun run, int room)
    {
        if (room != _field || run.LockerLeft(_field) > 0 || run.IsPortalOpen(_field, _hall))
        {
            return;
        }

        for (var button = 1; button <= Levers.Length; button++)
        {
            if (!run.IsButtonOn(_field, button))
            {
                return;
            }
        }

        run.UnlockPortal(_field, _hall);
        run.Message(Game18NConstString.ADoorHasOpened);
    }

    private static MonsterSpawn[] Pack(short vNum, params (short X, short Y)[] spots) =>
        Array.ConvertAll(spots, s => new MonsterSpawn(vNum, new Spot(s.X, s.Y)));
}

return new CastraRaid();
