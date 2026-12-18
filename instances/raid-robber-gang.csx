using System.Linq;

// The three rooms, the start points, the monsters, the commanders, the levers and what each of them calls, the
// reinforcements, Ibrahim's room and his loot follow packet traces of three won runs, which share one layout.
// Each room's door opens once its commanders are down and its counting levers pulled; the others are decoys.
public class RobberGangRaid : InstanceScript
{
    private const int LootSpread = 10;
    private const short Ibrahim = 1028;
    private const short EliteSamurai = 1352;
    private const short Assassin = 1353;
    private const short Hunter = 1354;
    private const short Bomber = 1355;
    private const short Neil = 1356;
    private const short Melki = 1357;
    private const short Keru = 1358;
    private const short Garton = 1359;
    private const short Shoran = 1360;
    private const short Shay = 1361;
    private const short Rockslide = 1378;
    private const short LeverOff = 1135;
    private const short LeverOn = 1136;
    private const byte CallsAt = 50;
    private static readonly TimeSpan ReinforcementPace = TimeSpan.FromSeconds(30);

    private static readonly Spot HideoutDoor = new(35, 43);
    private static readonly Spot PassFromHideout = new(30, 117);
    private static readonly Spot PassDoor = new(172, 30);
    private static readonly Spot BossRoomDoor = new(63, 29);
    private static readonly Spot BossAt = new(63, 59);
    private static readonly Spot LootAt = new(61, 39);

    private sealed record Lever(Spot At, bool IsDecoy = false, MonsterSpawn[]? Calls = null);

    private static readonly Lever[] HideoutLevers =
    [
        new(new Spot(109, 142), Calls: Pack(Assassin, (110, 150), (112, 150), (113, 144), (119, 147), (122, 145), (127, 146), (129, 144),
            (129, 149), (137, 149), (147, 149), (152, 150), (154, 147))),
        new(new Spot(60, 200), Calls: Pack(Bomber, (53, 203), (57, 200), (58, 200), (59, 206), (60, 208), (68, 202), (70, 203), (73, 203),
            (74, 204), (79, 206))),
        new(new Spot(80, 56), Calls: Pack(Hunter, (64, 49), (68, 40), (71, 47), (75, 50), (79, 39), (79, 39), (80, 40), (82, 43), (84, 37),
            (84, 45))),
        new(new Spot(78, 62)),
        new(new Spot(69, 27), IsDecoy: true, Calls: Pack(Hunter, (45, 40), (48, 39), (48, 44), (53, 42), (53, 43))),
        new(new Spot(72, 56), IsDecoy: true, Calls: Pack(Hunter, (43, 42), (46, 41), (54, 45), (59, 40), (61, 43))),
        new(new Spot(76, 56), IsDecoy: true),
        new(new Spot(49, 207), IsDecoy: true)
    ];

    // Neither trace pulls the last three decoys, so what they would call is not known.
    private static readonly Lever[] PassLevers =
    [
        new(new Spot(23, 134), Calls: Pack(Assassin, (22, 145), (22, 152), (32, 142), (34, 141), (34, 145), (34, 147), (34, 151), (35, 139),
            (35, 143), (35, 144))),
        new(new Spot(87, 209), Calls: Pack(Hunter, (123, 209), (123, 211), (124, 212), (127, 212), (127, 214), (131, 210), (135, 212),
            (135, 215), (137, 212), (139, 208), (139, 213), (140, 208), (141, 208), (151, 215), (152, 210))),
        new(new Spot(202, 209), Calls: Pack(Assassin, (195, 168), (195, 179), (195, 180), (196, 172), (196, 182), (198, 195), (199, 187),
            (200, 194), (201, 185), (201, 186), (202, 172), (202, 184), (202, 200), (204, 188), (204, 193))),
        new(new Spot(23, 137), IsDecoy: true, Calls: Pack(Bomber, (24, 161), (25, 167), (30, 162), (31, 163), (33, 162))),
        new(new Spot(199, 208), IsDecoy: true, Calls: Pack(Bomber, (171, 210), (173, 211), (174, 214), (182, 213), (193, 214), (195, 205),
            (196, 216))),
        new(new Spot(23, 131), IsDecoy: true),
        new(new Spot(205, 211), IsDecoy: true),
        new(new Spot(205, 206), IsDecoy: true),
        new(new Spot(202, 204), IsDecoy: true)
    ];

    private static readonly short CountedLevers = (short)HideoutLevers.Concat(PassLevers).Count(l => !l.IsDecoy);

    // Assassins come out of hiding in the first room as its 2nd, 3rd, 6th and 8th monster falls, whoever kills it.
    private static readonly (int Kills, MonsterSpawn[] Called)[] Ambushes =
    [
        (2, Pack(Assassin, (122, 111))),
        (3, Pack(Assassin, (47, 164), (47, 167), (58, 164), (58, 167))),
        (6, Pack(Assassin, (47, 169), (47, 171), (58, 169), (58, 171))),
        (8, Pack(Assassin, (47, 174), (58, 174)))
    ];

    private static readonly MonsterSpawn[] Reinforcements =
        Pack(EliteSamurai, (47, 39), (78, 39))
            .Concat(Pack(Assassin, (39, 47), (88, 47)))
            .Concat(Pack(Hunter, (35, 58), (93, 54)))
            .Concat(Pack(Bomber, (58, 33), (67, 33)))
            .ToArray();

    private static readonly ItemPile[] Loot =
    [
        new(13264, 3, 1), new(2048, 1, 1), new(2035, 1, 1), new(2040, 3, 1), new(2127, 2, 1), new(2136, 1, 1), new(2036, 1, 1),
        new(1092, 1, 1), new(1021, 1, 1), new(2043, 1, 1), new(1013, 1, 1),
        .. Array.ConvertAll(
        [
            19824, 19349, 19022, 19306, 19333, 19723, 19452, 19782, 19428, 19803, 19460, 19938, 19149, 19960, 19581,
            19937, 19346, 19772, 19015, 19304, 19183, 19970, 19055, 19305, 19549, 19646, 19868, 19816, 19833, 19732
        ], gold => new ItemPile(1046, 1, gold))
    ];

    private readonly int _hideout;
    private readonly int _pass;
    private readonly int _bossRoom;

    public RobberGangRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(9, "raid-robber-gang", "raid-robber-gang")
            .WithBoss(Ibrahim)
            .ForLevels(80, 99)
            .ForTeams(5, 15)
            .Requiring(1892, 1)
            .StartingAt(52, 131)
            .WithRoom(2591, out _hideout, 0, 2)
            .WithRoom(2592, out _pass, 0, 1)
            .WithRoom(2593, out _bossRoom, 0, 0)
            .WithObjective(ObjectiveKind.UseObject, LeverOff, CountedLevers)
            .WithReward(1877, 1)
            .WithReputation(2400)
            .WithRaidHudValue(25)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.StartClock(TimeSpan.FromHours(1));
        run.SpawnPortal(_hideout, HideoutDoor, _pass, PassFromHideout);
        run.SpawnPortal(_pass, PassFromHideout, _hideout, HideoutDoor);
        run.SpawnPortal(_pass, PassDoor, _bossRoom, BossRoomDoor);
        // The way back out of Ibrahim's room never opens.
        run.SpawnPortal(_bossRoom, BossRoomDoor, _pass, PassDoor);
        run.SetTargetLocker(_hideout, 2);
        run.SetTargetLocker(_pass, 2);
        run.SetMonsterLocker(_bossRoom, 1, Ibrahim);
        PlaceLevers(run, _hideout, HideoutLevers);
        PlaceLevers(run, _pass, PassLevers);

        run.Summon(_hideout,
            Commander(_hideout, Neil, (114, 104), EliteSamurai, (119, 120), (122, 115), (114, 120), (113, 120), (114, 116), (118, 112), (120, 118)),
            Commander(_hideout, Melki, (74, 43), Bomber, (79, 48), (85, 45), (79, 50), (84, 44), (81, 53), (88, 45), (81, 53)));
        run.Summon(_hideout, Pack(EliteSamurai, (49, 185), (52, 185), (55, 185), (107, 184), (110, 184), (114, 184), (117, 184), (136, 144),
            (136, 148), (141, 102), (141, 106), (147, 139), (153, 145), (154, 45), (173, 102), (173, 106), (174, 60), (178, 85)));
        run.Summon(_hideout, Pack(Assassin, (68, 39), (68, 48), (80, 39), (80, 48), (106, 38), (106, 49), (107, 207), (108, 111), (108, 120),
            (108, 128), (111, 164), (113, 38), (113, 49), (114, 164), (116, 199), (120, 38), (120, 49), (122, 120), (122, 128), (133, 99),
            (133, 109)));
        run.Summon(_hideout, Pack(Hunter, (49, 196), (51, 188), (53, 188), (56, 41), (56, 45), (57, 196), (87, 31), (89, 55), (108, 164),
            (108, 167), (110, 100), (112, 180), (113, 116), (117, 116), (117, 164), (117, 167), (118, 100), (125, 143), (125, 146), (125, 149),
            (141, 146), (149, 131), (155, 138), (172, 78), (175, 41), (176, 100), (176, 102), (176, 106), (176, 108), (177, 49), (179, 75)));
        run.Summon(_hideout, Pack(Bomber, (53, 198), (77, 204), (77, 207), (77, 210), (102, 42), (102, 45), (115, 205), (131, 125), (139, 128),
            (141, 46), (143, 122), (145, 41), (149, 104), (155, 124), (164, 43), (175, 68), (176, 104)));
        run.Summon(_hideout, Pack(Rockslide, (66, 43), (86, 43)));

        // No trace shows the share of his HP at which Keru calls for help, so he calls at the same half as the others.
        run.Summon(_pass,
            Commander(_pass, Keru, (87, 213), EliteSamurai, (87, 213), (87, 213), (87, 213), (87, 213), (87, 213), (96, 217), (93, 217)),
            Commander(_pass, Garton, (169, 85), Bomber, (171, 92), (179, 97), (169, 90), (173, 99), (171, 91), (176, 94), (170, 99)));
        run.Summon(_pass, Pack(EliteSamurai, (27, 150), (30, 150), (66, 172), (66, 212), (66, 213), (66, 214), (66, 215), (74, 186), (87, 186),
            (92, 169), (95, 166), (95, 172), (101, 186), (157, 90), (166, 207), (166, 215), (177, 149), (177, 155), (192, 96)));
        run.Summon(_pass, Pack(Assassin, (36, 177), (37, 166), (44, 166), (44, 177), (53, 166), (53, 177), (65, 188), (66, 205), (95, 168),
            (95, 170), (108, 188), (108, 204), (146, 62), (175, 211), (191, 61), (194, 210), (194, 212)));
        run.Summon(_pass, Pack(Hunter, (24, 143), (33, 139), (65, 212), (65, 213), (65, 214), (65, 215), (74, 193), (87, 194), (97, 166),
            (97, 172), (101, 194), (141, 92), (146, 99), (160, 86), (162, 76), (163, 127), (163, 133), (163, 139), (164, 74), (164, 91),
            (173, 91), (174, 74), (175, 77), (175, 127), (175, 133), (175, 139), (178, 86), (184, 89), (186, 96), (193, 208), (194, 162),
            (196, 208), (197, 161), (200, 161), (203, 160)));
        run.Summon(_pass, Pack(Bomber, (29, 170), (30, 163), (54, 170), (70, 213), (74, 202), (83, 215), (87, 202), (96, 213), (97, 168),
            (97, 170), (101, 202), (101, 215), (143, 66), (149, 59), (164, 115), (170, 211), (178, 67), (185, 146), (185, 158), (193, 64),
            (193, 214), (196, 214)));
        run.Summon(_pass, Pack(Rockslide, (74, 177), (76, 168), (85, 172), (146, 79), (163, 82), (167, 151), (169, 47), (169, 137), (170, 42),
            (170, 104), (175, 82), (181, 152), (191, 78)));

        run.Summon(_bossRoom, new MonsterSpawn(Ibrahim, BossAt, IsBoss: true));
        run.Summon(_bossRoom, Pack(Hunter, (62, 58), (64, 58)));
        run.Summon(_bossRoom, Pack(Shoran, (68, 62)));
        run.Summon(_bossRoom, Pack(Shay, (59, 62)));
    }

    // The whole team follows the first of them through a door, and Ibrahim's men keep coming while he stands.
    public override void OnRoomEntered(IInstanceRun run, int room)
    {
        if (room == _pass)
        {
            run.BringEveryone(_hideout, _pass, PassFromHideout);
        }
        else if (room == _bossRoom)
        {
            run.BringEveryone(_pass, _bossRoom, BossRoomDoor);
            run.At(run.Elapsed + ReinforcementPace, Reinforce);
        }
    }

    public override void OnRoomCleared(IInstanceRun run, int room) => OpenWhenReady(run, room);

    public override void OnButtonUsed(IInstanceRun run, int room, int button)
    {
        var levers = LeversOf(room);
        if (levers == null || button > levers.Length)
        {
            return;
        }

        if (levers[button - 1].Calls is { } called)
        {
            run.Summon(room, called);
        }

        OpenWhenReady(run, room);
    }

    public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
    {
        if (room == _hideout)
        {
            var kills = run.KillsIn(room);
            foreach (var (after, called) in Ambushes)
            {
                if (kills == after)
                {
                    run.Summon(room, called);
                }
            }

            return;
        }

        if (vNum != Ibrahim)
        {
            return;
        }

        run.Throw(_bossRoom, LootAt, LootSpread, Loot);
        run.Succeed();
    }

    public override void OnTimeout(IInstanceRun run) => run.Fail();

    private void Reinforce(IInstanceRun run)
    {
        if (run.LockerLeft(_bossRoom) == 0)
        {
            return;
        }

        run.Summon(_bossRoom, Reinforcements);
        run.At(run.Elapsed + ReinforcementPace, Reinforce);
    }

    private Lever[]? LeversOf(int room) => room == _hideout ? HideoutLevers : room == _pass ? PassLevers : null;

    private void OpenWhenReady(IInstanceRun run, int room)
    {
        var levers = LeversOf(room);
        var next = room == _hideout ? _pass : _bossRoom;
        if (levers == null || run.LockerLeft(room) > 0 || run.IsPortalOpen(room, next))
        {
            return;
        }

        for (var button = 1; button <= levers.Length; button++)
        {
            if (!levers[button - 1].IsDecoy && !run.IsButtonOn(room, button))
            {
                return;
            }
        }

        run.UnlockPortal(room, next);
        if (room == _pass)
        {
            run.UnlockPortal(_pass, _hideout);
        }

        run.Message(Game18NConstString.ADoorHasOpened);
    }

    private static void PlaceLevers(IInstanceRun run, int room, Lever[] levers)
    {
        for (var i = 0; i < levers.Length; i++)
        {
            run.PlaceButton(room, i + 1, levers[i].At, LeverOff, LeverOn, isDecoy: levers[i].IsDecoy);
        }
    }

    // A commander is one of the marked monsters the room's counter waits for, and calls seven men to its side once
    // its HP drops to half.
    private static MonsterSpawn Commander(int room, short vNum, (short X, short Y) at, short calls, params (short X, short Y)[] spots)
    {
        var called = Pack(calls, spots);
        return new MonsterSpawn(vNum, new Spot(at.X, at.Y), IsTarget: true,
            OnHpBelow: [new HpThreshold(CallsAt, run => run.Summon(room, called))]);
    }

    private static MonsterSpawn[] Pack(short vNum, params (short X, short Y)[] spots) =>
        Array.ConvertAll(spots, s => new MonsterSpawn(vNum, new Spot(s.X, s.Y)));
}

return new RobberGangRaid();
