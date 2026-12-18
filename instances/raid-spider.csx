using System.Linq;

// The nest, the start point, the monsters, the seven marked Black Spider Kings, the levers and what each of them
// does, the lair and the loot follow packet traces of two runs of the raid, a lost one and a won one. The packs the
// spider kings call around them when they are fought come from their own skills, so they are not here.
public class GiantBlackSpiderRaid : InstanceScript
{
    private const int LootSpread = 10;
    // A lever is pulled from up to 7 cells away; a trap lever moves whoever stands that close to it.
    private const short PullReach = 7;
    private const short GiantBlackSpider = 289;
    private const short BlackSpiderKing = 171;
    private const short SoldierSpider = 163;
    private const short WeakSpider = 214;
    private const short StrongSpider = 216;
    private const short ToxiSpider = 218;
    private const short LargeToxiSpider = 219;
    private const short WeakSpiderKing = 220;
    private const short StrongSpiderKing = 222;
    private const short Wasp = 224;
    private const short LargeWasp = 225;
    private const short AngryWiggler = 228;
    private const short Deathwitch = 252;
    private const short GhastlySpearman = 254;
    private const short AngrySkull = 257;
    private const short AngryLavaGolem = 261;
    private const short BrutalLavaGolem = 262;
    private const short SadDustDeath = 263;
    private const short MelancholyDustDeath = 264;
    private const short StrongDeathwitch = 268;
    private const short CursedSkullArcher = 273;
    private const short DustKing = 276;
    private const short PowerfulDustKing = 277;
    private const short LongLeggedSpider = 293;
    private const short FallingRock = 851;
    private const short BabySpider = 852;
    private const short LeverOff = 1135;
    private const short LeverOn = 1136;
    private const short TeleportBone = 1139;
    private const short TargetCount = 7;
    private static readonly Spot BossAt = new(33, 36);
    private static readonly Spot NestDoor = new(17, 6);
    private static readonly Spot LairDoor = new(33, 54);
    private static readonly Spot BoneAt = new(19, 119);

    private static readonly Spot[] Targets =
    [
        new(170, 170), new(174, 166), new(165, 166), new(26, 152), new(174, 125), new(6, 71), new(56, 34)
    ];

    // What a lever does once pulled: the monsters it calls on the spots the trace shows them, how many of a kind it
    // scatters over the whole nest, and where it throws whoever pulled it. Fourteen open the lair; the six decoys
    // only call monsters or throw the puller away. The order is the button ids'.
    private sealed record Lever(Spot At, bool IsDecoy = false, MonsterSpawn[]? Calls = null, short Scatters = 0,
        short ScatteredCount = 0, Spot? Throws = null);

    private static readonly Lever[] Levers =
    [
        new(new Spot(127, 161), Scatters: StrongSpider, ScatteredCount: 30),
        new(new Spot(75, 165), Scatters: AngryLavaGolem, ScatteredCount: 30),
        new(new Spot(118, 122), Scatters: FallingRock, ScatteredCount: 15),
        new(new Spot(59, 112), Calls: Pack(DustKing, (60, 105), (58, 100), (57, 104), (56, 104), (59, 106), (60, 98), (56, 99), (60, 100))),
        new(new Spot(128, 98), Calls: Pack(BlackSpiderKing, (119, 108), (144, 108), (150, 108), (170, 42), (123, 107), (158, 110), (158, 5),
            (140, 107), (143, 107), (118, 109), (160, 109), (124, 108), (129, 109), (127, 108))),
        new(new Spot(37, 15), Calls: Pack(FallingRock, (20, 11), (17, 13), (16, 8), (12, 10), (20, 8), (21, 9), (14, 12), (21, 11), (17, 9),
            (19, 11), (12, 11), (20, 13), (19, 11), (12, 13), (21, 10), (14, 13), (19, 10), (20, 13), (17, 10), (15, 8))),
        new(new Spot(168, 14), Calls: Pack(DustKing, (166, 15), (166, 12), (170, 16), (170, 15), (169, 15), (170, 14), (168, 13), (167, 13),
            (168, 14), (168, 15), (169, 12), (168, 12), (169, 12))),
        new(new Spot(41, 34)),
        new(new Spot(157, 13), Calls: Pack(SoldierSpider, (155, 13), (157, 12), (157, 13), (158, 13), (155, 14), (155, 13), (155, 15), (157, 13),
            (157, 11), (158, 14), (155, 11), (155, 14), (159, 13), (158, 15), (156, 12), (156, 11), (158, 15), (159, 11), (158, 14), (156, 11),
            (156, 15), (157, 11), (156, 14), (157, 12), (159, 14), (155, 15), (157, 12), (156, 12), (158, 13), (158, 14))),
        new(new Spot(157, 32), Calls: Pack(BabySpider, (158, 35), (155, 30), (165, 24), (167, 17), (158, 14), (153, 35), (162, 33), (168, 36),
            (167, 25), (159, 24), (158, 18), (155, 15), (168, 24), (157, 29), (158, 19), (161, 33), (167, 30), (161, 22), (170, 32), (164, 15),
            (171, 16), (156, 21), (153, 22), (158, 24), (160, 21), (164, 25), (158, 33), (172, 15), (163, 28), (163, 30))),
        new(new Spot(169, 35), Throws: new Spot(171, 107)),
        new(new Spot(28, 84)),
        new(new Spot(83, 6)),
        new(new Spot(83, 47)),
        new(new Spot(33, 100), IsDecoy: true, Calls: Pack(GhastlySpearman, (62, 70), (73, 75), (67, 74), (66, 75), (57, 71), (53, 72), (50, 74),
            (58, 74), (68, 74), (45, 74), (68, 72), (69, 75), (46, 74), (52, 72), (74, 74), (65, 70), (63, 73), (63, 70), (64, 71), (48, 71))),
        new(new Spot(117, 90), IsDecoy: true, Throws: new Spot(115, 171)),
        new(new Spot(58, 77), IsDecoy: true, Throws: new Spot(16, 83)),
        new(new Spot(44, 66), IsDecoy: true, Scatters: FallingRock, ScatteredCount: 30),
        new(new Spot(133, 122), IsDecoy: true, Calls: Pack(LongLeggedSpider, (128, 127), (140, 128), (132, 127), (133, 127), (118, 129),
            (146, 128), (136, 129), (117, 127), (137, 128), (135, 129), (140, 127), (144, 127), (141, 129), (134, 127))),
        new(new Spot(126, 122), IsDecoy: true, Calls: Pack(LongLeggedSpider, (85, 165), (84, 173), (84, 167), (87, 164), (88, 177), (88, 174),
            (83, 176), (84, 163), (88, 168), (84, 162)))
    ];

    private static readonly short CountedLevers = (short)Levers.Count(l => !l.IsDecoy);

    private static readonly ItemPile[] Loot =
    [
        new(13262, 3, 1), new(2039, 1, 1), new(2036, 2, 1), new(1029, 2, 1), new(1016, 1, 1), new(1013, 2, 1), new(1030, 1, 1),
        new(2047, 2, 1), new(1011, 1, 1), new(1092, 1, 1), new(2035, 1, 1), new(2048, 1, 1),
        .. Array.ConvertAll(
        [
            7813, 7232, 7382, 7076, 7126, 7355, 7380, 7402, 7169, 7655, 7936, 7774, 7969, 7728, 7982,
            7726, 7128, 7757, 7662, 7356, 7032, 7032, 7441, 7759, 7320, 7802, 7397, 7422, 7201, 7031
        ], gold => new ItemPile(1046, 1, gold))
    ];

    private readonly int _nest;
    private readonly int _lair;

    public GiantBlackSpiderRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(3, "raid-spider", "raid-spider")
            .WithBoss(GiantBlackSpider)
            .ForLevels(60, 79)
            .ForTeams(5, 15)
            .Requiring(1130, 1)
            .StartingAt(86, 177)
            .WithRoom(2531, out _nest, 0, 1)
            .WithRoom(2532, out _lair, 0, 0)
            .WithObjective(ObjectiveKind.KillMonster, BlackSpiderKing, TargetCount)
            .WithObjective(ObjectiveKind.UseObject, LeverOff, CountedLevers)
            .WithReward(9836, 1)
            .WithHelperReward(2320, 1)
            .WithReputation(1800)
            .WithRaidHudValue(25)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.StartClock(TimeSpan.FromHours(2));
        run.SpawnPortal(_nest, NestDoor, _lair, LairDoor);
        run.SpawnPortal(_lair, LairDoor, _nest, NestDoor);
        run.SetTargetLocker(_nest, TargetCount);
        run.SetMonsterLocker(_lair, 1, GiantBlackSpider);
        for (var i = 0; i < Levers.Length; i++)
        {
            run.PlaceButton(_nest, i + 1, Levers[i].At, LeverOff, LeverOn, isDecoy: Levers[i].IsDecoy);
        }

        // Nothing in the traces uses the bone, so it only stands where they show it.
        run.PlaceButton(_nest, Levers.Length + 1, BoneAt, TeleportBone, TeleportBone, isDecoy: true);

        run.Summon(_nest, Array.ConvertAll(Targets, at => new MonsterSpawn(BlackSpiderKing, at, IsTarget: true)));

        run.Summon(_nest, Pack(SoldierSpider, (27, 154), (26, 154), (24, 154), (28, 153), (24, 153), (23, 152), (28, 151), (24, 151), (28, 150),
            (26, 150), (115, 130), (111, 130), (113, 129), (110, 129), (114, 128), (109, 128), (111, 127), (50, 101), (68, 100), (43, 100), (68, 98),
            (40, 98), (16, 76), (21, 75), (17, 74), (22, 73), (14, 73), (24, 72), (19, 72), (15, 72), (16, 71), (13, 71), (18, 70), (13, 70),
            (22, 69), (18, 69), (15, 69), (14, 39), (13, 38), (13, 36), (14, 35), (14, 33), (13, 32)));
        run.Summon(_nest, Pack(BlackSpiderKing, (160, 109), (124, 109), (101, 109), (143, 106), (102, 98), (155, 97), (138, 97), (120, 87),
            (107, 65), (139, 64), (51, 53), (33, 53), (15, 52), (53, 37), (50, 34), (53, 31)));
        run.Summon(_nest, Pack(WeakSpider, (27, 170), (34, 169), (30, 169), (23, 169), (20, 169), (17, 169), (25, 166), (25, 165), (25, 164)));
        run.Summon(_nest, Pack(StrongSpider, (87, 149), (86, 149), (86, 148), (85, 148), (87, 147), (86, 147), (85, 147), (85, 147), (85, 146),
            (86, 145)));
        run.Summon(_nest, Pack(ToxiSpider, (115, 100), (114, 98), (116, 96), (114, 93), (114, 90)));
        run.Summon(_nest, Pack(LargeToxiSpider, (110, 168), (109, 166), (108, 164), (110, 161), (108, 159), (110, 157), (110, 152), (109, 149),
            (85, 149), (87, 148), (87, 148), (86, 148), (55, 148), (86, 147), (85, 147), (57, 147), (87, 146), (86, 146), (53, 146), (87, 145),
            (85, 145), (58, 145), (55, 144)));
        run.Summon(_nest, Pack(WeakSpiderKing, (170, 29), (155, 28), (169, 10), (155, 8)));
        run.Summon(_nest, Pack(StrongSpiderKing, (150, 154), (56, 146), (151, 139), (92, 100), (92, 92), (92, 80), (162, 78), (150, 78), (134, 78)));
        run.Summon(_nest, Pack(Wasp, (160, 36), (165, 33), (155, 33), (171, 31), (158, 28), (165, 27), (172, 24), (158, 22)));
        run.Summon(_nest, Pack(LargeWasp, (128, 145), (127, 145), (126, 145), (128, 144), (127, 144), (127, 144), (126, 144), (128, 143), (127, 143),
            (126, 143), (63, 136), (59, 135), (56, 135), (62, 134), (65, 133), (58, 133), (56, 133), (65, 132), (62, 132), (60, 132), (171, 104),
            (171, 103), (171, 102), (171, 101), (171, 100), (171, 99), (171, 99), (171, 98), (171, 97), (171, 96), (171, 95)));
        run.Summon(_nest, Pack(AngryWiggler, (34, 120), (33, 120), (32, 120), (31, 120), (34, 118), (33, 118), (32, 118), (31, 118), (33, 103),
            (36, 101), (31, 101), (36, 99), (31, 98), (172, 64), (171, 57), (171, 51), (171, 45)));
        run.Summon(_nest, Pack(Deathwitch, (131, 171), (143, 169), (119, 169), (10, 151), (8, 135)));
        run.Summon(_nest, Pack(GhastlySpearman, (73, 166), (73, 165), (71, 165), (74, 164), (72, 164), (56, 163), (57, 162), (55, 162), (54, 162)));
        run.Summon(_nest, Pack(AngrySkull, (140, 79), (117, 79), (131, 78), (127, 78), (110, 78), (137, 77), (122, 77), (107, 77), (162, 14),
            (154, 14), (169, 12), (167, 12), (172, 10), (164, 10), (161, 10), (158, 10), (155, 10), (152, 9), (170, 8), (166, 8), (164, 8), (160, 8),
            (166, 7), (156, 7), (162, 6), (159, 6)));
        run.Summon(_nest, Pack(AngryLavaGolem, (11, 156), (8, 150), (10, 144), (8, 138), (10, 133), (8, 127)));
        run.Summon(_nest, Pack(BrutalLavaGolem, (102, 100), (103, 97), (101, 97), (102, 96), (101, 93), (76, 74), (59, 74), (68, 72), (50, 71),
            (72, 70), (59, 70), (41, 70)));
        run.Summon(_nest, Pack(SadDustDeath, (11, 162), (130, 161), (125, 161), (129, 160), (126, 160), (130, 159), (9, 158), (8, 153), (11, 152),
            (10, 147), (8, 142), (10, 140), (10, 136), (47, 135), (41, 135), (8, 134), (44, 133), (38, 132), (8, 131), (10, 128), (101, 114),
            (101, 111), (99, 109), (100, 107), (102, 106), (100, 104)));
        run.Summon(_nest, Pack(MelancholyDustDeath, (148, 157), (152, 156), (150, 156), (149, 154), (151, 152), (150, 152), (151, 142), (150, 141),
            (153, 139), (150, 139), (152, 138), (150, 137), (46, 76), (67, 74), (40, 74), (61, 72), (55, 71), (31, 71), (46, 70)));
        run.Summon(_nest, Pack(StrongDeathwitch, (81, 117), (124, 77)));
        run.Summon(_nest, Pack(CursedSkullArcher, (39, 18), (35, 18), (43, 17), (33, 17), (46, 16), (42, 15), (33, 15), (29, 15), (44, 13), (37, 12)));
        run.Summon(_nest, Pack(DustKing, (177, 126), (171, 124), (175, 123), (176, 121), (173, 121), (151, 89), (145, 89), (159, 88), (155, 88),
            (140, 88), (135, 88)));
        run.Summon(_nest, Pack(PowerfulDustKing, (39, 36), (35, 35), (34, 33), (37, 32), (49, 17), (49, 15), (50, 13)));
        run.Summon(_nest, Pack(LongLeggedSpider, (76, 101), (71, 100), (40, 100), (138, 99), (134, 98), (74, 98), (151, 97), (146, 97), (141, 97),
            (131, 97), (129, 97), (126, 97), (160, 96), (158, 96), (154, 96), (147, 79), (168, 78), (154, 78), (165, 77), (159, 77), (141, 77),
            (18, 75), (16, 74), (20, 73), (21, 72), (18, 72), (12, 72), (25, 71), (21, 71), (16, 70), (11, 70), (20, 69), (16, 68), (73, 52),
            (73, 51), (74, 49), (72, 49), (73, 46), (71, 46), (73, 44), (74, 42), (72, 40)));
        run.Summon(_nest, Pack(FallingRock, (120, 47), (106, 47), (100, 47), (89, 47), (95, 46), (85, 46), (94, 42), (127, 41), (123, 41), (115, 41),
            (108, 41), (99, 41), (85, 41), (138, 40), (123, 35), (103, 35), (95, 35), (84, 35), (116, 34), (108, 34), (137, 33), (125, 29),
            (116, 29), (94, 29), (107, 28), (99, 28), (137, 25), (92, 24), (126, 23), (120, 23), (111, 23), (102, 23), (83, 23), (137, 19),
            (131, 18), (125, 18), (118, 18), (111, 18), (98, 17), (90, 17), (82, 17), (136, 12), (124, 11), (97, 11), (92, 11), (84, 11), (113, 10),
            (105, 10), (85, 6), (128, 5), (123, 5), (116, 5), (107, 5), (101, 5), (94, 5), (90, 5)));
        run.Summon(_nest, Pack(BabySpider, (135, 172), (113, 172), (151, 171), (147, 171), (129, 171), (126, 171), (124, 171), (119, 171),
            (117, 171), (115, 171), (144, 170), (140, 170), (137, 170), (134, 170), (127, 170), (117, 170), (113, 170), (148, 169), (121, 169),
            (116, 169), (113, 169), (171, 168), (166, 164), (171, 163), (171, 156), (171, 141), (162, 139), (158, 120), (167, 119), (90, 118),
            (88, 118), (83, 118), (79, 118), (74, 118), (91, 115), (73, 114), (92, 111), (71, 109), (91, 108), (72, 107), (19, 83), (18, 83),
            (17, 83), (15, 83), (17, 82), (16, 82), (18, 81), (16, 81), (33, 55), (48, 54), (14, 54), (54, 53), (47, 52), (37, 52), (30, 52),
            (17, 51), (14, 51), (48, 35), (52, 34), (38, 34), (51, 32), (45, 31)));
        run.Summon(_lair, new MonsterSpawn(GiantBlackSpider, BossAt, IsBoss: true));
        run.Summon(_lair, Pack(SoldierSpider, (53, 41), (53, 39), (53, 37), (53, 35), (53, 33), (53, 31), (52, 40), (52, 38), (52, 36), (52, 34),
            (52, 32), (33, 18), (15, 39), (15, 37), (15, 34), (15, 33), (14, 40), (14, 38), (14, 36), (14, 34), (14, 32), (14, 30)));
    }

    // The whole team follows the first of them through the door into the lair.
    public override void OnRoomEntered(IInstanceRun run, int room)
    {
        if (room == _lair)
        {
            run.BringEveryone(_nest, _lair, LairDoor);
        }
    }

    public override void OnRoomCleared(IInstanceRun run, int room) => OpenWhenReady(run, room);

    public override void OnButtonUsed(IInstanceRun run, int room, int button)
    {
        if (room != _nest || button > Levers.Length)
        {
            return;
        }

        var lever = Levers[button - 1];
        if (lever.Throws is { } to)
        {
            run.Teleport(_nest, lever.At, PullReach, to);
        }

        if (lever.Calls is { } called)
        {
            run.Summon(_nest, called);
        }

        if (lever.ScatteredCount > 0)
        {
            var scattered = new MonsterSpawn[lever.ScatteredCount];
            for (var i = 0; i < scattered.Length; i++)
            {
                scattered[i] = new MonsterSpawn(lever.Scatters, run.RandomCell(_nest));
            }

            run.Summon(_nest, scattered);
        }

        OpenWhenReady(run, room);
    }

    public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
    {
        if (vNum != GiantBlackSpider)
        {
            return;
        }

        run.Throw(_lair, BossAt, LootSpread, Loot);
        run.Succeed();
    }

    public override void OnTimeout(IInstanceRun run) => run.Fail();

    private void OpenWhenReady(IInstanceRun run, int room)
    {
        if (room != _nest || run.LockerLeft(_nest) > 0 || run.IsPortalOpen(_nest, _lair))
        {
            return;
        }

        for (var button = 1; button <= Levers.Length; button++)
        {
            if (!Levers[button - 1].IsDecoy && !run.IsButtonOn(_nest, button))
            {
                return;
            }
        }

        run.UnlockPortal(_nest, _lair);
        run.Message(Game18NConstString.ADoorHasOpened);
    }

    private static MonsterSpawn[] Pack(short vNum, params (short X, short Y)[] spots) =>
        Array.ConvertAll(spots, s => new MonsterSpawn(vNum, new Spot(s.X, s.Y)));
}

return new GiantBlackSpiderRaid();
