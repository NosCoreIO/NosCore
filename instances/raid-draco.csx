using System.Collections.Generic;

// The rooms, the start point, the lever, the portals, Lord Draco's spot, his sounds, the timing of his leap,
// the fireballs, the summons and the loot follow one packet trace of the raid. That trace shows two leaps,
// 25.3 seconds apart, the first 25.5 seconds after the team reached his lair, so what sets a leap off is
// assumed to be that clock alone. It shows his summons at the first leap only, when the second came with all
// of them dead, so they are assumed to come at each leap that finds none left. Where the fireballs and the
// summons appear is drawn at random over the lair. His skill 1225 is in his data but not in the trace, so he
// is kept from casting it.
public class DracoRaid : RaidScript
{
    private const short LordDraco = 2034;
    private const short Fireball = 2048;
    private const short FlameGiant = 2043;
    private const short LavaSpirit = 2044;
    private const short Breath = 1223;
    private const short Leap = 1224;
    private const short NeverSeen = 1225;
    private const short AfterLanding = 1226;
    private const short LandingMark = 4431;
    private const short LeverOff = 1000;
    private const short LeverOn = 1045;
    private const int Fireballs = 20;
    private const int SummonsOfEachKind = 10;
    private const int LootSpread = 10;
    private static readonly Spot BossAt = new(22, 13);
    private static readonly Spot CaveDoor = new(16, 1);
    private static readonly Spot LairDoor = new(21, 41);

    private static readonly TimeSpan FirstLeap = TimeSpan.FromSeconds(25.5);
    private static readonly TimeSpan LeapEvery = TimeSpan.FromSeconds(25.3);
    private static readonly TimeSpan FireballsAfter = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SummonsAfter = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan MarkAfter = TimeSpan.FromSeconds(7);
    private static readonly TimeSpan LandingAfter = TimeSpan.FromSeconds(8.65);

    private static readonly Dictionary<short, SkillSounds> Sounds = new()
    {
        [Breath] = new SkillSounds(1719, 1720),
        [Leap] = new SkillSounds(1722, 1723),
        [AfterLanding] = new SkillSounds(1432),
    };

    private static readonly ItemPile[] Loot =
    [
        new(13268, 1, 1), new(1021, 3, 1), new(1022, 2, 1), new(1009, 5, 3), new(1010, 5, 1), new(1012, 5, 3),
        new(1013, 5, 3), new(2511, 3, 1), new(2348, 3, 1), new(1046, 8, 20000)
    ];

    private readonly int _cave;
    private readonly int _lair;

    public DracoRaid()
        : base(TimeSpan.FromHours(1))
    {
        Definition = InstanceDefinitionBuilder.Named(16, "raid-draco", "raid-draco")
            .WithBoss(LordDraco)
            .ForLevels(75, 99)
            .ForTeams(5, 15)
            .LimitedToWinsPerDay(5)
            .Requiring(5500, 1)
            .StartingAt(16, 38)
            .WithRoom(214, out _cave, 0, 1)
            .WithRoom(220, out _lair, 0, 0)
            .WithReward(9871, 1)
            .WithSpecialReward(2522, 1)
            .WithReputation(2250)
            .WithRaidHudValue(25)
            .Build();
        Gates = [new LeverGate(_cave, _lair, [new Spot(16, 19)], LeverOff, LeverOn)];
    }

    protected override void Prepare(IInstanceRun run)
    {
        run.SpawnPortal(_cave, CaveDoor, _lair, LairDoor);
        run.SpawnPortal(_lair, LairDoor, _cave, CaveDoor);
        run.SetMonsterLocker(_lair, 1, LordDraco);
        run.Summon(_lair, new MonsterSpawn(LordDraco, BossAt, IsBoss: true,
            OrderedSkills: [Leap, NeverSeen], Sounds: Sounds));
    }

    public override void OnRoomEntered(IInstanceRun run, int room)
    {
        if (room != _lair)
        {
            return;
        }

        var summonsLeft = new int[1];
        run.At(run.Elapsed + FirstLeap, r => LeapUp(r, summonsLeft));
    }

    private void LeapUp(IInstanceRun run, int[] summonsLeft)
    {
        var start = run.Elapsed;
        run.Leap(_lair, LordDraco, Leap);
        run.At(start + FireballsAfter, r => r.Summon(_lair, Scatter(Fireball, Fireballs, r, null)));
        run.At(start + SummonsAfter, r =>
        {
            if (summonsLeft[0] > 0)
            {
                return;
            }

            summonsLeft[0] = 2 * SummonsOfEachKind;
            Action<IInstanceRun> fell = _ => summonsLeft[0]--;
            r.Summon(_lair, Scatter(FlameGiant, SummonsOfEachKind, r, fell));
            r.Summon(_lair, Scatter(LavaSpirit, SummonsOfEachKind, r, fell));
        });
        run.At(start + MarkAfter, r => r.MarkLanding(_lair, LordDraco, LandingMark));
        run.At(start + LandingAfter, r =>
        {
            r.Land(_lair, LordDraco);
            r.Cast(_lair, LordDraco, AfterLanding);
        });
        run.At(start + LeapEvery, r => LeapUp(r, summonsLeft));
    }

    // Each on a cell of the lair drawn at random.
    private MonsterSpawn[] Scatter(short vNum, int count, IInstanceRun run, Action<IInstanceRun>? onDeath)
    {
        var spawns = new MonsterSpawn[count];
        for (var i = 0; i < count; i++)
        {
            spawns[i] = new MonsterSpawn(vNum, run.RandomCell(_lair), OnDeath: onDeath);
        }

        return spawns;
    }

    public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
    {
        if (vNum == LordDraco)
        {
            run.ThrowWhereFell(_lair, LordDraco, LootSpread, Loot);
        }

        base.OnMonsterKilled(run, room, vNum);
    }
}

return new DracoRaid();
