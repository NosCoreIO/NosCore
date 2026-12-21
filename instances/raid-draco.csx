// The rooms, the start cells, the lever, the portals, Lord Draco's cell, the waves he calls and the loot follow
// a packet trace of the raid. The trace is one fast run that ended before a third wave, so what comes after the
// second one, and how a lost run ends, are not known.
public class DracoRaid : InstanceScript
{
    private const int LootSpread = 10;
    private const short LordDraco = 2034;
    private const short Meteor = 2048;
    private const short FlameGiant = 2043;
    private const short LavaSpirit = 2044;
    private const short LeverOff = 1000;
    private const short LeverOn = 1045;
    private const int Lever = 1;
    private static readonly Spot BossAt = new(22, 13);
    private static readonly Spot LobbyDoor = new(16, 1);
    private static readonly Spot LairDoor = new(21, 41);

    // When each wave lands, counted from the team reaching the lair. A wave follows Lord Draco taking flight.
    private static readonly TimeSpan FirstMeteors = TimeSpan.FromSeconds(27.5);
    private static readonly TimeSpan FirstGuards = TimeSpan.FromSeconds(29.5);
    private static readonly TimeSpan SecondMeteors = TimeSpan.FromSeconds(53);

    private static readonly MonsterSpawn[] FirstMeteorWave = Pack(Meteor,
        (34, 26), (20, 22), (7, 28), (20, 10), (34, 6), (30, 14), (31, 31), (23, 25), (28, 24), (39, 20),
        (20, 32), (16, 21), (17, 26), (13, 13), (20, 24), (30, 7), (26, 27), (14, 10), (32, 16), (15, 15));

    private static readonly MonsterSpawn[] Guards =
    [
        .. Pack(FlameGiant, (12, 15), (23, 32), (25, 35), (22, 21), (40, 12), (22, 21), (16, 32), (22, 21), (29, 21), (35, 15)),
        .. Pack(LavaSpirit, (22, 21), (14, 17), (39, 11), (26, 29), (21, 36), (25, 22), (28, 19), (22, 21), (29, 11), (22, 21))
    ];

    private static readonly MonsterSpawn[] SecondMeteorWave = Pack(Meteor,
        (15, 27), (20, 37), (23, 36), (37, 16), (26, 28), (4, 13), (9, 28), (4, 19), (23, 9), (16, 6),
        (26, 15), (19, 6), (10, 20), (16, 6), (33, 21), (21, 26), (16, 8), (17, 30), (14, 32), (9, 15));

    private static readonly ItemPile[] Loot =
    [
        new ItemPile(13268, 1, 1), new ItemPile(1021, 3, 1), new ItemPile(1022, 2, 1), new ItemPile(1009, 5, 3),
        new ItemPile(1010, 5, 1), new ItemPile(1012, 5, 3), new ItemPile(1013, 5, 3), new ItemPile(2511, 3, 1),
        new ItemPile(2348, 3, 1), new ItemPile(1046, 8, 20000)
    ];

    private readonly int _lobby;
    private readonly int _lair;

    public DracoRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(16, "raid-draco", "raid-draco")
            .WithBoss(LordDraco)
            .ForLevels(75, 99)
            .ForTeams(5, 15)
            .Requiring(5500, 1)
            .StartingAt(16, 38)
            .WithRoom(214, out _lobby, 0, 1)
            .WithRoom(220, out _lair, 0, 0)
            .WithReward(9871, 1)
            .WithSpecialReward(2522, 1)
            .WithReputation(2250)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.StartClock(TimeSpan.FromHours(1));
        run.PlaceButton(_lobby, Lever, new Spot(16, 19), LeverOff, LeverOn);
        run.SpawnPortal(_lobby, LobbyDoor, _lair, LairDoor);
        run.SpawnPortal(_lair, LairDoor, _lobby, LobbyDoor);
        run.Summon(_lair, new MonsterSpawn(LordDraco, BossAt, IsBoss: true));
    }

    public override void OnButtonUsed(IInstanceRun run, int room, int button)
    {
        if (room != _lobby || run.IsPortalOpen(_lobby, _lair))
        {
            return;
        }

        run.UnlockPortal(_lobby, _lair);
        run.Message(Game18NConstString.ADoorHasOpened);
    }

    public override void OnRoomEntered(IInstanceRun run, int room)
    {
        if (room != _lair)
        {
            return;
        }

        run.At(run.Elapsed + FirstMeteors, r => r.Summon(_lair, FirstMeteorWave));
        run.At(run.Elapsed + FirstGuards, r => r.Summon(_lair, Guards));
        run.At(run.Elapsed + SecondMeteors, r => r.Summon(_lair, SecondMeteorWave));
    }

    public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
    {
        if (vNum != LordDraco)
        {
            return;
        }

        run.Throw(_lair, BossAt, LootSpread, Loot);
        run.Succeed();
    }

    public override void OnTimeout(IInstanceRun run) => run.Fail();

    private static MonsterSpawn[] Pack(short vNum, params (short X, short Y)[] spots) =>
        Array.ConvertAll(spots, s => new MonsterSpawn(vNum, new Spot(s.X, s.Y)));
}

return new DracoRaid();
