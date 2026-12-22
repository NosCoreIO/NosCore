using System.Linq;

// The hall, the two start cells, the monsters, the tests and their timings, the portals and the loot follow a
// packet trace of the raid. The whole raid is one map: each test opens a portal that carries the team on.
// During the prayer the guards come every eight seconds, each on one of the seven cells the crusaders hold; the
// trace is one run, so which cell each one takes is drawn anew rather than replayed.
public class ZenasRaid : BossRaidScript
{
    // The trace lands loot up to 10 cells from where it is thrown.
    private const int LootSpread = 10;
    private const short Zenas = 2504;
    private const short Crusader = 2505;
    private const short GuardianKnight = 2506;
    private const short GuardianCommander = 2507;
    private const short GuardianMage = 2508;
    private const short Priest = 2509;
    private const short Initiate = 2549;
    private const short PriestessKelly = 2550;
    private const short PriestessMolly = 2551;
    private const short ArchangelLucifer = 2553;

    private static readonly Spot[] CrusaderCells =
        [new(151, 208), new(147, 217), new(151, 226), new(168, 209), new(160, 229), new(168, 225), new(172, 217)];

    public ZenasRaid() : base(23, "raid-zenas", Zenas)
    {
        Levels(85, 99);
        Teams(5, 15);
        Requires(5883, 1);
        Clock(TimeSpan.FromHours(1));
        Start(90, 103);
        AlsoStart(245, 102);
        Reward(9844, 1);
        Reputation(2700);
        HudValue(20);
        InAct6();
        Loot(LootSpread,
            new(13270, 1, 1), new(2036, 2, 1), new(2035, 1, 1), new(1029, 2, 1), new(2170, 1, 1), new(2044, 1, 1),
            new(1092, 2, 1), new(1013, 1, 1), new(2048, 2, 1), new(2127, 1, 1), new(1046, 30, 5000));

        var hall = Room(2602, 0, 0);
        hall.Spawn(Monster(Zenas).At(160, 128).Boss())
            .Spawn(Pack(GuardianKnight, (90, 261), (77, 214), (69, 235), (249, 236), (248, 208), (222, 265), (218, 239), (206, 204), (199, 254), (185, 227), (180, 290), (171, 291), (164, 291), (157, 291), (147, 291), (103, 194), (132, 229), (111, 205), (106, 245), (101, 193)))
            .Spawn(Pack(GuardianCommander, (97, 227), (87, 261), (79, 195), (76, 193), (71, 232), (71, 196), (69, 192), (66, 234), (247, 233), (222, 262), (221, 268), (220, 238), (209, 202), (207, 206), (202, 257), (195, 278), (189, 193), (188, 230), (143, 244), (134, 228), (134, 201), (132, 282), (132, 232), (118, 240), (114, 257), (108, 204)))
            .Spawn(Pack(GuardianMage, (92, 260), (87, 241), (68, 232), (253, 215), (180, 254), (153, 132), (212, 160), (246, 236), (220, 242), (217, 235), (199, 256), (196, 251), (185, 230), (140, 244), (132, 228), (132, 198), (130, 231), (116, 255), (113, 259), (113, 205), (109, 206), (100, 276), (100, 225)))
            .Spawn(Pack(Priest, (98, 229), (69, 237), (233, 246), (224, 267), (222, 288), (222, 285), (221, 240), (221, 235), (218, 288), (202, 185), (196, 254), (142, 242), (139, 247), (232, 97), (131, 201), (117, 257), (116, 259), (116, 216), (110, 290), (110, 208), (109, 286), (105, 287), (101, 174)));

        After(TimeSpan.FromSeconds(10), warning => warning.Say(Game18NConstString.ZenasFirstTestWillStart));
        After(TimeSpan.FromSeconds(30), start => FirstTest(start.In(hall)));

        // The prayer of the third test.
        hall.Every(TimeSpan.FromSeconds(8), wave => wave.Spawn(
                Monster(GuardianKnight).AtOneOf(CrusaderCells),
                Monster(GuardianCommander).AtOneOf(CrusaderCells),
                Monster(GuardianMage).AtOneOf(CrusaderCells)),
                from: TimeSpan.FromSeconds(6))
            .OnClockOut(prayed => prayed
                .Say(Game18NConstString.ZenasAllTestPassed)
                .After(TimeSpan.FromSeconds(6), way => way.TeamPortal(new(160, 203), new(159, 170))));
    }

    // Guards close in on both start cells; the west pack falling passes the test.
    private static void FirstTest(RoomEvent test)
    {
        var west = test.Squad(
        [
            .. Shouting(Pack(GuardianKnight, (102, 116), (103, 102), (93, 102), (75, 98), (74, 89), (85, 113), (92, 112))),
            .. Pack(GuardianCommander, (87, 108), (99, 119), (99, 91), (73, 120), (99, 100), (79, 109), (72, 92)),
            .. Pack(GuardianMage, (103, 116), (91, 106), (80, 115), (106, 93), (103, 95), (86, 88), (93, 113))
        ]).OnRouted(FirstTestPassed);

        test.Call(west)
            .Spawn(Shouting(Pack(GuardianKnight, (231, 80), (215, 122), (218, 93), (238, 80), (246, 106), (221, 106), (239, 76))))
            .Spawn(Pack(GuardianCommander, (216, 78), (239, 123), (252, 90), (216, 116), (253, 108), (217, 113), (234, 81)))
            .Spawn(Pack(GuardianMage, (245, 102), (230, 122), (233, 111), (253, 118), (219, 115), (231, 95), (231, 84)));
    }

    private static void FirstTestPassed(RoomEvent passed) => passed
        .TeamPortal(new(91, 149), new(88, 175))
        .Say(Game18NConstString.ZenasFirstTestPassed)
        .After(TimeSpan.FromSeconds(30), second => second
            .Say(Game18NConstString.ArchangelLuciferZenas13thWingAppeared)
            .Spawn(Monster(ArchangelLucifer).At(160, 269).OnDeath(SecondTestPassed)));

    // The guards go home and the Second Squad gathers to hold the circle for a minute while Priestess Kelly prays.
    private static void SecondTestPassed(RoomEvent passed) => passed
        .Dismiss(GuardianKnight, GuardianCommander, GuardianMage, Priest)
        .Throw(new(160, 269), LootSpread, new(2136, 2, 1), new(2035, 2, 1), new(1013, 3, 1), new(2048, 1, 1),
            new(2040, 1, 1), new(2043, 1, 1), new(2044, 2, 1), new(2036, 1, 1))
        .Say(Game18NConstString.ZenasSecondTestPassed)
        .After(TimeSpan.FromSeconds(5), way => way.TeamPortal(new(160, 247), new(160, 217)))
        .After(TimeSpan.FromSeconds(30), prayer => prayer
            .Spawn(
                Npc(PriestessKelly).At(160, 217).Says(Game18NConstString.ProtectMeDuringPrayer),
                Npc(PriestessMolly).At(160, 214),
                Npc(Initiate).At(160, 204).Ally())
            .Spawn(CrusaderCells.Select(cell => Npc(Crusader).At(cell.X, cell.Y).Ally()).ToArray())
            .StartRoomClock(TimeSpan.FromMinutes(1)));

    private static IMonster[] Shouting(IMonster[] guards) =>
        guards.Select(guard => guard.Says(Game18NConstString.StopPunishEvilForces)).ToArray();
}

return new ZenasRaid();
