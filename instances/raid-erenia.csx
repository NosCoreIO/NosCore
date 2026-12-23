using System.Linq;

// The hall, the start cell, the monsters, the tests and their timings, the portals and the loot follow a
// packet trace of one run (15 players, entry to Erenia's death in 3 min 17 s).
// The whole raid is one map: each test opens a portal that carries the team on.
//
// Unknown, the trace not showing it:
// - what ends the run when the 20-minute red clock started on entry runs out (Amon fell first; the clock's
//   second value, 6000, is not sent);
// - what calls Erenia's kiss: the trace has three, 17 and 16.6 s apart, the first 2 s after she was first hit
//   (at 96%, 55% and 13% of her HP), so a clock and her HP fit it alike. Here it comes 2 s after her first hit
//   and every 17 s after that;
// - who is kissed: two players were each time in the first two kisses, at random as far as the trace tells;
//   nobody was seen moved by the third, which brought four Commanders instead of two;
// - each kissed player came back to 160,165 alone, when their own Commander fell or 15 s after the kiss;
//   the script brings back everyone in the kiss cell once both of a kiss's Commanders fell or after 15 s;
// - whether Amon's three guards are his skill or the raid's: they came 6 s after he appeared.
public class EreniaRaid : BossRaidScript
{
    private const short Erenia = 2514;
    private const short GuardianKnight = 2516;
    private const short GuardianCommander = 2517;
    private const short GuardianMage = 2518;
    private const short Priest = 2519;
    private const short OverseerAmon = 2552;
    private const short BrokenSeal = 2555;
    private const short GuardianStone = 2556;
    private const short CrusaderCommander = 2535;
    private const int LootSpread = 10;

    private static readonly Spot KissCell = new(160, 217);
    private static readonly Spot BackFromKiss = new(160, 165);
    private const short KissReach = 12;

    // The Commanders each kiss brings; a kiss after the third brings as many as the third.
    private static readonly IMonster[][] KissCommanders =
    [
        Pack(GuardianCommander, (159, 227), (169, 216)),
        Pack(GuardianCommander, (159, 227), (169, 216)),
        Pack(GuardianCommander, (159, 227), (169, 216), (150, 216), (150, 216))
    ];

    public EreniaRaid() : base(24, "raid-erenia", Erenia)
    {
        Levels(85, 99);
        Teams(5, 15);
        Requires(5882, 1);
        Clock(TimeSpan.FromHours(1));
        Start(81, 107);
        Reward(9845, 1);
        Reputation(2700);
        HudValue(25);
        InAct6(raidfPackets: false);
        Loot(LootSpread,
            new(13271, 1, 1), new(2135, 2, 1), new(2039, 1, 1), new(2044, 1, 1), new(2043, 2, 1), new(1021, 1, 1),
            new(2048, 1, 1), new(1092, 1, 1), new(1030, 1, 1), new(2035, 2, 1), new(2136, 1, 1), new(1046, 30, 5000));

        var hall = Room(2605, 0, 0);
        hall.ClearedAfter(1, Erenia)
            .Spawn(Monster(Erenia).At(160, 129).Boss()
                .OnFirstHit(struck => struck.Every(TimeSpan.FromSeconds(17), Kiss, from: TimeSpan.FromSeconds(2)))
                .OnDeath(fallen => fallen.Dismiss()))
            .Spawn(Pack(Priest, (96, 240), (82, 234), (75, 211), (202, 202), (196, 277), (188, 255), (183, 249), (158, 256), (115, 263), (106, 238), (106, 224), (100, 239)))
            .Spawn(Pack(GuardianMage, (99, 199), (98, 251), (87, 212), (234, 243), (204, 207), (200, 259), (199, 282), (198, 273), (194, 254), (188, 250), (168, 272), (117, 210), (110, 265), (109, 248), (106, 249), (102, 250)))
            .Spawn(Pack(GuardianCommander, (80, 238), (78, 233), (237, 243), (211, 259), (206, 256), (204, 204), (202, 273), (200, 251), (198, 209), (193, 247), (189, 243), (174, 251), (162, 281), (120, 266), (118, 237), (115, 239), (111, 241), (108, 242)))
            .Spawn(Pack(GuardianKnight, (98, 246), (97, 208), (93, 246), (88, 246), (83, 248), (77, 198), (73, 234), (240, 238), (238, 185), (237, 201), (230, 240), (229, 222), (218, 257), (213, 254), (209, 251), (205, 275), (204, 248), (199, 277), (199, 245), (196, 201), (194, 241), (190, 238), (160, 264), (120, 269), (115, 196), (113, 263)))
            .Spawn(Npc(CrusaderCommander).At(242, 106).Ally());

        // The tests run on a 20-minute red clock started on entry; the five Broken Seals falling raise the Guardian Stone.
        OnStart(start => start.In(hall)
            .StartRoomClock(TimeSpan.FromMinutes(20))
            .Call(start.In(hall).Squad(Pack(BrokenSeal, (77, 235), (234, 240), (205, 279), (201, 205), (116, 267)))
                .OnRouted(SealsBroken)));
        After(TimeSpan.FromSeconds(10), warning => warning.Say(Game18NConstString.EreniasfirsttestWillStartShortly));
        After(TimeSpan.FromSeconds(30), start => FirstTest(start.In(hall)));
    }

    // Erenia's angels ambush the team on its start cell; all of them falling passes the test.
    private static void FirstTest(RoomEvent test) => test.Call(test.Squad(
        [
            .. Pack(GuardianKnight, (80, 102), (70, 92), (92, 89), (101, 115), (82, 107), (78, 120), (92, 105), (85, 117))
                .Select(knight => knight.Says(Game18NConstString.ItsAnAmbushSneekyAngels)),
            .. Pack(GuardianCommander, (102, 105), (79, 95), (90, 103), (90, 103), (90, 103), (90, 103), (90, 103), (90, 103)),
            Monster(GuardianMage).At(90, 103).Count(8)
        ]).OnRouted(passed => passed
            .Say(Game18NConstString.YouvepassedEreniasFirstTestTheSecondWillSoonBegin)
            .After(TimeSpan.FromSeconds(5), way => way.TeamPortal(new(90, 153), new(85, 170)))));

    // The line the trace shows as the seals fall is 2214, whose name speaks of the first test.
    private static void SealsBroken(RoomEvent broken) => broken
        .Say(Game18NConstString.EreniasFirstTestWillStart)
        .After(TimeSpan.FromSeconds(10), stone => stone.Spawn(Monster(GuardianStone).At(235, 166).OnDeath(StoneBroken)));

    private static void StoneBroken(RoomEvent broken) => broken
        .After(TimeSpan.FromSeconds(3), way => way.TeamPortal(new(236, 169), new(220, 128)))
        .After(TimeSpan.FromSeconds(6), overseer => overseer
            .Spawn(Monster(OverseerAmon).At(240, 104).OnDeath(AmonFell))
            .After(TimeSpan.FromSeconds(6), guards => guards.Spawn(
                Monster(GuardianKnight).At(242, 108), Monster(GuardianCommander).At(243, 110), Monster(GuardianMage).At(245, 110))));

    private static void AmonFell(RoomEvent fallen) => fallen
        .Dismiss(GuardianKnight, GuardianCommander, GuardianMage, Priest)
        .Throw(new(241, 105), LootSpread, new(2035, 1, 1), new(2047, 4, 1), new(2039, 1, 1), new(2170, 3, 1),
            new(2040, 1, 1), new(2136, 1, 1), new(2043, 1, 1), new(2044, 1, 1))
        .StopRoomClock()
        .After(TimeSpan.FromSeconds(6), way => way.TeamPortal(new(247, 101), new(159, 167)));

    // Erenia's kiss of death sends two players to her side of the hall, where Commanders fall on them; they come back
    // once the Commanders are down or fifteen seconds on.
    private static void Kiss(RoomEvent kiss, int number) => kiss
        .SayAs(Erenia, Game18NConstString.HeytakethiskissofdeathMuah)
        .TeleportRandomPlayers(2, KissCell, Game18NConstString.TheKissOfAGoddessWow)
        .Call(kiss.Squad(KissCommanders[Math.Min(number, KissCommanders.Length - 1)])
            .OnRouted(routed => routed.Teleport(KissCell, KissReach, BackFromKiss)))
        .After(TimeSpan.FromSeconds(15), over => over
            .Teleport(KissCell, KissReach, BackFromKiss)
            .Dismiss(GuardianCommander));
}

return new EreniaRaid();
