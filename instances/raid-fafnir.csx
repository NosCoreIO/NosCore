using System.Linq;

// Greedy Fafnir, after packet traces of the official raid and the monsters' and skills' own data. Fafnir's skills, the
// traps' strikes, their reach and their damage all come from the data: the script only says when the traps come, who
// he swallows, what the mouth gives and where his breath spares.
//
// - Wind Pressure (1480) raises a wall of seven fire traps along the south of the lair.
// - Dragon Dread (1478) brings a meteor storm, and two meteors fall every few seconds anyway.
// - His paws keep throwing dowsing rods and gold into the lair.
// - Devour (1479) swallows half to all but one of the players standing in the lair (official 2026-12-18, four players:
//   two or three, wherever they stood), with their pets, into his mouth for 60 s; they come back out at (86, 88):
//   five teeth broken give the team five lives, three or four send the players back, fewer heal him and he keeps them.
// - A safe circle is hidden in the lair from the start; a dowsing rod used on it shows it to the whole lair. At 80, 60,
//   40, 20 and 10% he warns ("I will melt you all!") and breathes three seconds later, killing everyone but on that
//   circle, which opens as he does; three seconds on it closes and another one is hidden.
public class FafnirRaid : InstanceScript
{
    private const short Fafnir = 2619;
    private const int Lever = 1;
    // Jajamaru's skill that summons his miniatures (Mini Jajamaru, 416) cannot be cast anywhere in the raid.
    private const short JajamaruMiniatures = 887;

    private const short WindPressure = 1480;
    private const short DragonDread = 1478;
    private const short Devour = 1479;
    private const short Breath = 1477;

    private const short FireTrap = 2633;
    private const short SmallMeteor = 2637;
    private const short BigMeteor = 2638;
    private const short DowsingRod = 2458;
    private const short Gold = 1046;

    private static readonly Spot Lair = new(88, 66);
    private static readonly Spot Mouth = new(10, 16);
    private static readonly Spot Back = new(86, 88);

    // Where the meteors fall, the paws throw and a breath may spare: the open floor of the lair, x 72 to 102, y 62 to 92.
    private static readonly Spot Floor = new(87, 77);
    private const short FloorRadius = 15;

    // The two markers stand in the lair and the mouth for the whole raid and never act.
    private static readonly MonsterSpawn[] Markers =
    [
        new(2628, new Spot(88, 67), IsHostile: false),
        new(2629, new Spot(11, 12), IsHostile: false),
    ];

    // The fire wall stands on the same seven cells each time.
    private static readonly Spot[] FireWall =
    [
        new(79, 90), new(80, 92), new(83, 92), new(86, 92), new(89, 92), new(92, 92), new(94, 90),
    ];

    // Each tooth dies to a set number of hits whatever their damage: monster.dat gives 40 to the small broken tooth
    // up to 70 to a fang. Their data gives their basic attack no chance to hit: they never strike.
    private static readonly MonsterSpawn[] Teeth =
    [
        new(2627, new Spot(16, 6), IsHostile: false),
        new(2626, new Spot(14, 22), IsHostile: false),
        new(2625, new Spot(4, 11), IsHostile: false),
        new(2624, new Spot(16, 13), IsHostile: false),
        new(2624, new Spot(6, 20), IsHostile: false),
    ];

    // The teeth come and the mouth's clock starts a little after the players land in it, as the dialog Fafnir opens
    // on those he swallows (3150, the client shutting its windows and dropping its selection for it) closes; it
    // closes once more a second later. They are slowed (card 641) for the minute in the mouth.
    private static readonly TimeSpan TeethAfter = TimeSpan.FromSeconds(2.2);
    private static readonly TimeSpan ClosedAgainAfter = TimeSpan.FromSeconds(1.1);
    private const int SwallowDialog = 3150;
    private const short Swallowed = 641;
    private const short MouthRadius = 20;
    private static readonly TimeSpan MouthTime = TimeSpan.FromSeconds(60);
    // Those he keeps leave the raid a few seconds after he has healed.
    private static readonly TimeSpan KeptFor = TimeSpan.FromSeconds(5);
    private const int TeethForLives = 5;
    private const int TeethToGetOut = 3;
    private const short LivesForAllTeeth = 5;

    // The warning, the breath and the circle closing again, as the official raid sends them (2026-12-08 and 12-14:
    // msgi 3 2289, the circle opening with the deaths three seconds later, gone three seconds after).
    private static readonly TimeSpan BreathAfterWarning = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan CircleOpenFor = TimeSpan.FromSeconds(3);
    private static readonly byte[] BreathAt = [80, 60, 40, 20, 10];

    // Two meteors fall together every two to four seconds, and a storm of shrinking waves follows Dragon Dread.
    private static readonly TimeSpan[] MeteorGaps = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)];
    private static readonly TimeSpan StormStart = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan StormWaveGap = TimeSpan.FromSeconds(2);
    private static readonly int[] StormWaves = [17, 13, 9, 6, 4, 2];

    // The paws throw from their two spots every three to six seconds.
    private static readonly Spot[] Paws = [new(78, 70), new(99, 65)];
    private const int ThrowSpread = 12;

    private const string MouthKey = "mouth";
    private const string BreathKey = "breath";
    private const string CircleKey = "circle";

    private readonly int _corridor;
    private readonly int _lair;

    // One devour's mouth: open until it closes, and how many teeth have broken in it.
    private sealed class Jaws
    {
        public bool Open = true;
        public int Broken;
        public TimeSpan ClosedAt;
    }

    // His wind and his Dragon Dread come further apart than their cooldowns (16 and 23 s) say (official, 2026-12-15 to
    // 12-17, 66 winds 32 to 55 s apart but for a few longer, 47 Dragon Dreads 46 to 79 s apart).
    private static readonly (int From, int To) WindRestSeconds = (32, 55);
    private static readonly (int From, int To) DreadRestSeconds = (46, 79);

    // He swallows again no sooner than this after his mouth has closed (official, 2026-12-08 and 12-14: 59 to 80 s
    // after it closed, 111 to 127 s between two devours, though the skill itself cools down in 55 s).
    private static readonly TimeSpan SwallowsAgainAfter = TimeSpan.FromSeconds(55);

    public FafnirRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(26, "raid-fafnir", "raid-fafnir")
            .WithBoss(Fafnir)
            .ForLevels(85, 99)
            .ForTeams(4, 15)
            .LimitedTo(5)
            .Requiring(5857, 1)
            .StartingAt(65, 78)
            .WithRoom(2611, out _corridor, 0, 1)
            .WithRoom(2610, out _lair, 0, 0)
            .WithReward(4775, 1)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.StartClock(TimeSpan.FromHours(1));
        foreach (var room in new[] { _corridor, _lair })
        {
            run.ForbidSkill(room, JajamaruMiniatures);
        }
        run.SpawnPortal(_corridor, new Spot(102, 86), _lair, new Spot(101, 83));
        run.PlaceButton(_corridor, Lever, new Spot(101, 91), 1000, 1045);
        run.Summon(_lair, Markers);
        run.Summon(_lair, new MonsterSpawn(Fafnir, Lair, IsBoss: true,
            OnHpBelow: BreathAt.Select(percent => new HpThreshold(percent, Breathe)).ToArray()));
        HideCircle(run);
    }

    // The circle the next breath spares: there from the start, and again after each breath (official, 2026-12-08: a
    // rod found it at 97 %, the 80 % breath spared that cell, and the next rod found another).
    private void HideCircle(IInstanceRun run)
    {
        var circle = run.RandomCell(_lair, Floor, FloorRadius);
        run.State[CircleKey] = circle;
        run.HideSafeCircle(_lair, circle);
    }

    public override void OnButtonUsed(IInstanceRun run, int room, int button) => run.UnlockPortal(_corridor, _lair);

    // The lair comes alive the first time anyone walks in, and the whole team follows the first one through the portal.
    public override void OnRoomEntered(IInstanceRun run, int room)
    {
        if (room == _lair)
        {
            run.BringEveryone(_corridor, _lair, new Spot(101, 83));
            MeteorsLater(run, 0);
            ThrowLater(run, 0);
            ThrowLater(run, 1);
        }
    }

    public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
    {
        if (vNum == Fafnir)
        {
            run.Succeed();
        }
    }

    public override void OnTimeout(IInstanceRun run) => run.Fail();

    public override void OnMonsterCast(IInstanceRun run, int room, short vNum, short skill)
    {
        if (vNum != Fafnir || room != _lair)
        {
            return;
        }

        switch (skill)
        {
            case WindPressure:
                run.Summon(_lair, FireWall.Select(cell => new MonsterSpawn(FireTrap, cell)).ToArray());
                Rest(run, WindPressure, WindRestSeconds);
                break;
            case DragonDread:
                Rest(run, DragonDread, DreadRestSeconds);
                for (var wave = 0; wave < StormWaves.Length; wave++)
                {
                    var meteors = StormWaves[wave];
                    run.At(run.Elapsed + StormStart + StormWaveGap * wave, r => DropMeteors(r, meteors));
                }

                break;
            case Devour:
                Swallow(run);
                break;
        }
    }

    private void Rest(IInstanceRun run, short skill, (int From, int To) seconds) =>
        run.RestSkill(_lair, Fafnir, skill, TimeSpan.FromSeconds(Random.Shared.Next(seconds.From, seconds.To + 1)));

    private void DropMeteors(IInstanceRun run, int count)
    {
        for (var i = 0; i < count; i++)
        {
            run.Summon(_lair, new MonsterSpawn(i % 2 == 0 ? SmallMeteor : BigMeteor, run.RandomCell(_lair, Floor, FloorRadius)));
        }
    }

    private void MeteorsLater(IInstanceRun run, int beat) => run.At(run.Elapsed + MeteorGaps[beat % MeteorGaps.Length], r =>
    {
        DropMeteors(r, 2);
        MeteorsLater(r, Random.Shared.Next(MeteorGaps.Length));
    });

    // Each paw throws one to three rods and one to three heaps of gold at a time.
    private void ThrowLater(IInstanceRun run, int paw) => run.At(run.Elapsed + TimeSpan.FromSeconds(Random.Shared.Next(3, 7)), r =>
    {
        r.Throw(_lair, Paws[paw], ThrowSpread,
            new ItemPile(DowsingRod, (short)Random.Shared.Next(1, 4), 1),
            new ItemPile(Gold, (short)Random.Shared.Next(1, 4), Random.Shared.Next(10, 16)));
        ThrowLater(r, paw);
    });

    private void Swallow(IInstanceRun run)
    {
        if (run.State.TryGetValue(MouthKey, out var last) && last is Jaws previous
            && (previous.Open || run.Elapsed - previous.ClosedAt < SwallowsAgainAfter))
        {
            return;
        }

        var jaws = new Jaws();
        run.State[MouthKey] = jaws;
        var players = run.PlayersIn(_lair);
        var swallowed = Random.Shared.Next(Math.Max(1, players / 2), Math.Max(1, players - 1) + 1);
        run.Devour(_lair, Fafnir, (short)swallowed, Mouth, SwallowDialog, Swallowed);
        run.At(run.Elapsed + TeethAfter, r =>
        {
            r.CloseDevour(_lair, Mouth, MouthRadius);
            r.At(r.Elapsed + ClosedAgainAfter, rr => rr.CloseDevour(_lair, Mouth, MouthRadius));
            r.Summon(_lair, Teeth.Select(t => t with
            {
                OnDeath = rr =>
                {
                    if (jaws.Open && ++jaws.Broken >= TeethForLives)
                    {
                        Close(rr, jaws);
                    }
                }
            }).ToArray());
            r.StartRoomClock(_lair, MouthTime);
            r.At(r.Elapsed + MouthTime, rr =>
            {
                if (jaws.Open)
                {
                    Close(rr, jaws);
                }
            });
        });
    }

    private void Close(IInstanceRun run, Jaws jaws)
    {
        jaws.Open = false;
        jaws.ClosedAt = run.Elapsed;
        run.StopRoomClock(_lair);
        foreach (var vNum in Teeth.Select(t => t.VNum).Distinct())
        {
            run.Dismiss(_lair, vNum);
        }

        if (jaws.Broken >= TeethForLives)
        {
            run.AddLives(LivesForAllTeeth);
        }

        if (jaws.Broken >= TeethToGetOut)
        {
            run.Teleport(_lair, Mouth, 20, Back);
            return;
        }

        run.Heal(_lair, Fafnir);
        run.Message(_lair, Game18NConstString.ItsSoDelicious);
        run.At(run.Elapsed + KeptFor, r => r.SendOut(_lair, Mouth, 20));
    }

    // He warns, and three seconds later everyone off the hidden circle burns; the circle shows as he breathes, then
    // closes and another is hidden.
    private void Breathe(IInstanceRun run)
    {
        if (run.State.ContainsKey(BreathKey) || !run.State.TryGetValue(CircleKey, out var hidden) || hidden is not Spot circle)
        {
            return;
        }

        run.State[BreathKey] = true;
        run.Announce(_lair, Game18NConstString.IWillMeltYouAll);
        run.At(run.Elapsed + BreathAfterWarning, r =>
        {
            r.Cast(_lair, Fafnir, Breath, circle);
            r.OpenSafeCircle(_lair);
            r.At(r.Elapsed + CircleOpenFor, rr =>
            {
                rr.CloseSafeCircle(_lair);
                rr.State.Remove(BreathKey);
                HideCircle(rr);
            });
        });
    }
}

return new FafnirRaid();
