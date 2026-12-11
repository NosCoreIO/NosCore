using System.Linq;

// The hall, the start cell, the monsters, the tests and their timings, the portals and the loot follow a
// packet trace of one run (15 players, entry to Erenia's death in 3 min 17 s).
// The whole raid is one map: each test opens a portal that carries the team on.
//
// Unknown, the trace not showing it:
// - what ends the run when the 20-minute red clock started on entry runs out (Amon fell first; the clock's
//   second value, 6000, is not sent);
// - what calls Erenia's kiss: the trace has three, 17 and 16.6 s apart, the first 2 s after she was first hit
//   (at 96%, 55% and 13% of her HP). Here it comes 2 s after her first hit and every 17 s after that;
// - who is kissed: two players were each time in the first two kisses, at random as far as the trace tells;
//   nobody was seen moved by the third, which brought four Commanders instead of two;
// - each kissed player came back to 160,165 alone, when their own Commander fell or 15 s after the kiss;
//   the script brings back everyone in the kiss cell once both of a kiss's Commanders fell or after 15 s;
// - whether Amon's three guards are his skill or the raid's: they came 6 s after he appeared.
public class EreniaRaid : InstanceScript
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

    private static readonly TimeSpan TestsClock = TimeSpan.FromMinutes(20);
    private static readonly TimeSpan KissLength = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan KissesEvery = TimeSpan.FromSeconds(17);
    private static readonly Spot KissCell = new(160, 217);
    private static readonly Spot BackFromKiss = new(160, 165);
    private const short KissReach = 12;
    private const int LootSpread = 10;

    private static readonly Spot[] Seals = [new(77, 235), new(234, 240), new(205, 279), new(201, 205), new(116, 267)];

    // The Commanders each kiss brings; a kiss after the third brings as many as the third.
    private static readonly Spot[][] KissCommanders =
    [
        [new(159, 227), new(169, 216)],
        [new(159, 227), new(169, 216)],
        [new(159, 227), new(169, 216), new(150, 216), new(150, 216)]
    ];

    private readonly int _hall;

    public EreniaRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(24, "raid-erenia", "raid-erenia")
            .WithBoss(Erenia)
            .ForLevels(85, 99)
            .ForTeams(5, 15)
            .Requiring(5882, 1)
            .StartingAt(81, 107)
            .WithRoom(2605, out _hall, 0, 0)
            .WithReward(9845, 1)
            .WithRaidHudValue(25)
            .InAct6(raidfPackets: false)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.StartClock(TimeSpan.FromHours(1));
        run.StartRoomClock(_hall, TestsClock);
        run.SetMonsterLocker(_hall, 1, Erenia);

        var kissing = new bool[1];
        run.Summon(_hall, new MonsterSpawn(Erenia, new Spot(160, 129), IsBoss: true, OnHit: r =>
        {
            if (!kissing[0])
            {
                kissing[0] = true;
                r.At(r.Elapsed + TimeSpan.FromSeconds(2), k => Kiss(k, 0));
            }
        }));

        var sealsLeft = new int[] { Seals.Length };
        Action<IInstanceRun> sealBroken = r =>
        {
            if (--sealsLeft[0] == 0)
            {
                SealsBroken(r);
            }
        };
        run.Summon(_hall, Array.ConvertAll(Seals, s => new MonsterSpawn(BrokenSeal, s, OnDeath: sealBroken)));
        run.Summon(_hall, Pack(Priest, (96, 240), (82, 234), (75, 211), (202, 202), (196, 277), (188, 255), (183, 249), (158, 256), (115, 263), (106, 238), (106, 224), (100, 239)));
        run.Summon(_hall, Pack(GuardianMage, (99, 199), (98, 251), (87, 212), (234, 243), (204, 207), (200, 259), (199, 282), (198, 273), (194, 254), (188, 250), (168, 272), (117, 210), (110, 265), (109, 248), (106, 249), (102, 250)));
        run.Summon(_hall, Pack(GuardianCommander, (80, 238), (78, 233), (237, 243), (211, 259), (206, 256), (204, 204), (202, 273), (200, 251), (198, 209), (193, 247), (189, 243), (174, 251), (162, 281), (120, 266), (118, 237), (115, 239), (111, 241), (108, 242)));
        run.Summon(_hall, Pack(GuardianKnight, (98, 246), (97, 208), (93, 246), (88, 246), (83, 248), (77, 198), (73, 234), (240, 238), (238, 185), (237, 201), (230, 240), (229, 222), (218, 257), (213, 254), (209, 251), (205, 275), (204, 248), (199, 277), (199, 245), (196, 201), (194, 241), (190, 238), (160, 264), (120, 269), (115, 196), (113, 263)));
        run.SummonNpcs(_hall, new NpcSpawn(CrusaderCommander, new Spot(242, 106), IsAlly: true));

        run.At(TimeSpan.FromSeconds(10), r => r.Message(Game18NConstString.EreniasfirsttestWillStartShortly));
        run.At(TimeSpan.FromSeconds(30), FirstTest);
    }

    // Erenia's angels ambush the team on its start cell; all of them falling passes the test.
    private void FirstTest(IInstanceRun run)
    {
        var left = new int[1];
        Action<IInstanceRun> fell = r =>
        {
            if (--left[0] == 0)
            {
                FirstTestPassed(r);
            }
        };

        var ambush = Pack(GuardianKnight, (80, 102), (70, 92), (92, 89), (101, 115), (82, 107), (78, 120), (92, 105), (85, 117))
            .Select(m => m with { Says = Game18NConstString.ItsAnAmbushSneekyAngels })
            .Concat(Pack(GuardianCommander, (102, 105), (79, 95), (90, 103), (90, 103), (90, 103), (90, 103), (90, 103), (90, 103)))
            .Concat(Pack(GuardianMage, (90, 103), (90, 103), (90, 103), (90, 103), (90, 103), (90, 103), (90, 103), (90, 103)))
            .Select(m => m with { OnDeath = fell })
            .ToArray();
        left[0] = ambush.Length;
        run.Summon(_hall, ambush);
    }

    private void FirstTestPassed(IInstanceRun run)
    {
        run.Message(Game18NConstString.YouvepassedEreniasFirstTestTheSecondWillSoonBegin);
        run.At(run.Elapsed + TimeSpan.FromSeconds(5), r => r.SpawnTeamPortal(_hall, new Spot(90, 153), new Spot(85, 170)));
    }

    // The five Broken Seals down, the Guardian Stone rises ten seconds later. The line the trace shows then is
    // 2214, whose name speaks of the first test.
    private void SealsBroken(IInstanceRun run)
    {
        run.Message(Game18NConstString.EreniasFirstTestWillStart);
        run.At(run.Elapsed + TimeSpan.FromSeconds(10), r => r.Summon(_hall, new MonsterSpawn(GuardianStone, new Spot(235, 166))));
    }

    private void StoneBroken(IInstanceRun run)
    {
        run.At(run.Elapsed + TimeSpan.FromSeconds(3), r => r.SpawnTeamPortal(_hall, new Spot(236, 169), new Spot(220, 128)));
        run.At(run.Elapsed + TimeSpan.FromSeconds(6), r =>
        {
            r.Summon(_hall, new MonsterSpawn(OverseerAmon, new Spot(240, 104)));
            r.At(r.Elapsed + TimeSpan.FromSeconds(6), g => g.Summon(_hall, new MonsterSpawn(GuardianKnight, new Spot(242, 108)),
                new MonsterSpawn(GuardianCommander, new Spot(243, 110)), new MonsterSpawn(GuardianMage, new Spot(245, 110))));
        });
    }

    private void AmonFell(IInstanceRun run)
    {
        foreach (var guard in new[] { GuardianKnight, GuardianCommander, GuardianMage, Priest })
        {
            run.Dismiss(_hall, guard);
        }

        run.Throw(_hall, new Spot(241, 105), LootSpread, new ItemPile(2035, 1, 1), new ItemPile(2047, 4, 1), new ItemPile(2039, 1, 1),
            new ItemPile(2170, 3, 1), new ItemPile(2040, 1, 1), new ItemPile(2136, 1, 1), new ItemPile(2043, 1, 1),
            new ItemPile(2044, 1, 1));
        run.StopRoomClock(_hall);
        run.At(run.Elapsed + TimeSpan.FromSeconds(6), r => r.SpawnTeamPortal(_hall, new Spot(247, 101), new Spot(159, 167)));
    }

    // Erenia's kiss of death sends two players to her side of the hall, where Commanders fall on them.
    private void Kiss(IInstanceRun run, int kiss)
    {
        var standing = new int[1];
        Action<IInstanceRun> commanderFell = r =>
        {
            if (--standing[0] == 0)
            {
                r.Teleport(_hall, KissCell, KissReach, BackFromKiss);
            }
        };

        var commanders = KissCommanders[Math.Min(kiss, KissCommanders.Length - 1)];
        standing[0] = commanders.Length;
        run.Say(_hall, Erenia, Game18NConstString.HeytakethiskissofdeathMuah);
        run.TeleportRandomPlayers(_hall, 2, KissCell, Game18NConstString.TheKissOfAGoddessWow);
        run.Summon(_hall, Array.ConvertAll(commanders, s => new MonsterSpawn(GuardianCommander, s, OnDeath: commanderFell)));
        run.At(run.Elapsed + KissLength, r =>
        {
            r.Teleport(_hall, KissCell, KissReach, BackFromKiss);
            r.Dismiss(_hall, GuardianCommander);
        });
        run.At(run.Elapsed + KissesEvery, r => Kiss(r, kiss + 1));
    }

    public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
    {
        switch (vNum)
        {
            case GuardianStone:
                StoneBroken(run);
                break;
            case OverseerAmon:
                AmonFell(run);
                break;
            case Erenia:
                run.Dismiss(_hall);
                run.Throw(_hall, new Spot(167, 149), LootSpread, new ItemPile(13271, 1, 1), new ItemPile(2135, 2, 1), new ItemPile(2039, 1, 1),
                    new ItemPile(2044, 1, 1), new ItemPile(2043, 2, 1), new ItemPile(1021, 1, 1), new ItemPile(2048, 1, 1),
                    new ItemPile(1092, 1, 1), new ItemPile(1030, 1, 1), new ItemPile(2035, 2, 1), new ItemPile(2136, 1, 1),
                    new ItemPile(1046, 30, 5000));
                run.Succeed();
                break;
        }
    }

    public override void OnTimeout(IInstanceRun run) => run.Fail();

    private static MonsterSpawn[] Pack(short vNum, params (short X, short Y)[] spots) =>
        Array.ConvertAll(spots, s => new MonsterSpawn(vNum, new Spot(s.X, s.Y)));
}

return new EreniaRaid();
