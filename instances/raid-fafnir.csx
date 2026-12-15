using System.Linq;

// The rooms, the start point, the lever, the portal, Fafnir's spot, the mouth and its five teeth follow packet traces
// of the raid. The mouth is a walled pocket of Fafnir's own map: devour (at 80, 60, 40 and 20% and every few minutes)
// sends everyone in the room there with their pets for 60 s, and breaking three teeth sends them back. Fafnir's
// breaths, traps and meteors are not known well enough to be here, nor his healing when the mouth closes on them.
public class FafnirRaid : InstanceScript
{
    private const short Fafnir = 2619;
    private const int Lever = 1;
    private const int TeethToBreak = 3;

    private static readonly Spot Lair = new(88, 66);
    private static readonly Spot Mouth = new(10, 16);
    private static readonly Spot Back = new(92, 80);
    // Each hit takes a share of a tooth's HP whatever its damage, the easiest teeth the biggest share.
    private static readonly MonsterSpawn[] Teeth =
    [
        new(2627, new Spot(16, 6), IsHostile: false, PercentPerHit: 10),
        new(2626, new Spot(14, 22), IsHostile: false, PercentPerHit: 8),
        new(2625, new Spot(4, 11), IsHostile: false, PercentPerHit: 5),
        new(2624, new Spot(16, 13), IsHostile: false, PercentPerHit: 4),
        new(2624, new Spot(6, 20), IsHostile: false, PercentPerHit: 4),
    ];
    private static readonly TimeSpan MouthTime = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan DevourEvery = TimeSpan.FromMinutes(3);

    private readonly int _corridor;
    private readonly int _lair;

    // The run a script is handed is a new wrapper at each call, so a run's state cannot be kept against it: the mouth
    // is open while the lair's clock runs, and what one devour has broken lives with the teeth it summoned.
    private sealed class Jaws
    {
        public bool Open = true;
        public int Broken;
    }

    public FafnirRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(26, "raid-fafnir", "raid-fafnir")
            .WithBoss(Fafnir)
            .ForLevels(85, 99)
            .ForTeams(4, 15)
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
        run.SpawnPortal(_corridor, new Spot(102, 86), _lair, new Spot(101, 83));
        run.PlaceButton(_corridor, Lever, new Spot(101, 91), 1000, 1045);
        run.Summon(_lair, new MonsterSpawn(Fafnir, Lair, IsBoss: true, OnHpBelow:
        [
            new HpThreshold(80, Devour),
            new HpThreshold(60, Devour),
            new HpThreshold(40, Devour),
            new HpThreshold(20, Devour),
        ]));
    }

    public override void OnButtonUsed(IInstanceRun run, int room, int button) => run.UnlockPortal(_corridor, _lair);

    // The run calls this once per room, the first time anyone walks in.
    public override void OnRoomEntered(IInstanceRun run, int room)
    {
        if (room == _lair)
        {
            DevourLater(run, TimeSpan.FromSeconds(30));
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

    private void DevourLater(IInstanceRun run, TimeSpan after) => run.At(run.Elapsed + after, r =>
    {
        Devour(r);
        DevourLater(r, DevourEvery);
    });

    private void Devour(IInstanceRun run)
    {
        if (run.RoomClockOf(_lair) != null)
        {
            return;
        }

        var jaws = new Jaws();
        run.Teleport(_lair, Lair, 146, Mouth);
        run.Summon(_lair, Teeth.Select(t => t with
        {
            OnDeath = r =>
            {
                if (jaws.Open && ++jaws.Broken >= TeethToBreak)
                {
                    Spit(r, jaws);
                }
            }
        }).ToArray());
        run.StartRoomClock(_lair, MouthTime);
        run.At(run.Elapsed + MouthTime, r =>
        {
            if (jaws.Open)
            {
                Spit(r, jaws);
            }
        });
    }

    private void Spit(IInstanceRun run, Jaws jaws)
    {
        jaws.Open = false;
        run.StopRoomClock(_lair);
        foreach (var vNum in Teeth.Select(t => t.VNum).Distinct())
        {
            run.Dismiss(_lair, vNum);
        }

        run.Teleport(_lair, Mouth, 20, Back);
    }
}

return new FafnirRaid();
