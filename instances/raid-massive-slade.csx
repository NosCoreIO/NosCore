// No packet trace of this raid exists yet, so the layout is NosCore's own: the monsters are the ones the raid is
// known to hold, spread over the field's walkable cells, with the start, the levers and the boss door far apart.
// Ten marked Petrified Slades and four levers open the Massive Slade's room. A trace should
// replace every position here.
public class MassiveSladeRaid : InstanceScript
{
    private const short MassiveSlade = 286;
    private const short PetrifiedSlade = 166;
    private const short LeverOff = 1135;
    private const short LeverOn = 1136;
    private const short TargetCount = 10;
    private static readonly Spot BossAt = new(44, 42);
    private static readonly Spot FieldDoor = new(65, 59);
    private static readonly Spot LairDoor = new(40, 58);

    private static readonly Spot[] Levers = [new(125, 39), new(74, 216), new(195, 211), new(138, 174)];

    private static readonly Spot[] Targets =
    [
        new(205, 158), new(188, 34), new(147, 227), new(86, 164), new(138, 97), new(31, 121), new(22, 28), new(213, 97), new(163, 136), new(40, 183)
    ];

    private readonly int _field;
    private readonly int _lair;

    public MassiveSladeRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(4, "raid-massive-slade", "raid-massive-slade")
            .ForLevels(70, 89)
            .ForTeams(5, 15)
            .Requiring(1131, 1)
            .StartingAt(21, 228)
            .WithRoom(2541, out _field, 0, 1)
            .WithRoom(2542, out _lair, 0, 0)
            .WithObjective(ObjectiveKind.KillMonster, PetrifiedSlade, TargetCount)
            .WithObjective(ObjectiveKind.UseObject, LeverOff, (short)Levers.Length)
            .WithReward(4688, 1)
            .WithReputation(2100)
            .WithRaidHudValue(25)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.StartClock(TimeSpan.FromHours(2));
        run.SpawnPortal(_field, FieldDoor, _lair, LairDoor);
        run.SpawnPortal(_lair, LairDoor, _field, FieldDoor);
        run.SetTargetLocker(_field, TargetCount);
        run.SetMonsterLocker(_lair, 1, MassiveSlade);
        for (var i = 0; i < Levers.Length; i++)
        {
            run.PlaceButton(_field, i + 1, Levers[i], LeverOff, LeverOn);
        }

        run.Summon(_field, Array.ConvertAll(Targets, at => new MonsterSpawn(PetrifiedSlade, at, IsTarget: true)));
        run.Summon(_field, Pack(164, (67, 66), (71, 70), (67, 67), (70, 70), (70, 66), (67, 70)));
        run.Summon(_field, Pack(164, (107, 130), (109, 128), (108, 128), (106, 128), (108, 124), (112, 130)));
        run.Summon(_field, Pack(164, (164, 69), (166, 65), (163, 70), (167, 70), (165, 69), (164, 70)));
        run.Summon(_field, Pack(165, (106, 199), (109, 197), (108, 196), (109, 195)));
        run.Summon(_field, Pack(165, (75, 118), (74, 117), (74, 119), (71, 117)));
        run.Summon(_field, Pack(209, (56, 147), (58, 149), (52, 145)));
        run.Summon(_field, Pack(211, (103, 88), (98, 90), (100, 83), (103, 87), (100, 91)));
        run.Summon(_field, Pack(213, (162, 195), (159, 193)));
        run.Summon(_field, Pack(272, (27, 75), (27, 72), (31, 77), (30, 78), (29, 77)));
        run.Summon(_field, Pack(273, (195, 125), (192, 120), (193, 125), (191, 120), (196, 125)));
        run.Summon(_field, Pack(274, (198, 64), (199, 64), (198, 62), (199, 63), (200, 61)));
        run.Summon(_field, Pack(275, (44, 96), (46, 98), (44, 95), (48, 99), (45, 99)));
        run.Summon(_field, Pack(276, (95, 55), (96, 54)));
        run.Summon(_field, Pack(277, (44, 53), (41, 52)));
        run.Summon(_field, Pack(292, (18, 147), (21, 148), (20, 148), (21, 145), (17, 147)));
        run.Summon(_field, Pack(164, (189, 180), (191, 182), (188, 180), (188, 177), (191, 179), (188, 181)));
        run.Summon(_field, Pack(165, (217, 197), (217, 196), (216, 196), (216, 197)));
        run.Summon(_field, Pack(272, (164, 105), (168, 102), (167, 107), (165, 103), (167, 106)));
        run.Summon(_field, Pack(274, (131, 148), (132, 148), (126, 142), (126, 145), (128, 142)));
        run.Summon(_field, Pack(292, (129, 69), (129, 66), (129, 72), (130, 74), (128, 66)));
        run.Summon(_field, Pack(209, (18, 193), (22, 196), (19, 199)));
        run.Summon(_field, Pack(211, (191, 81), (193, 80), (190, 80), (192, 88), (192, 85)));
        run.Summon(_field, Pack(273, (104, 223), (98, 220), (100, 219), (99, 219), (100, 222)));
        run.Summon(_field, Pack(275, (166, 167), (167, 165), (167, 167), (165, 163), (167, 169)));
        run.Summon(_field, Pack(164, (160, 29), (161, 32), (163, 32), (164, 27), (165, 31), (162, 31)));
        run.Summon(_field, Pack(292, (174, 224), (176, 221), (174, 226), (176, 226), (179, 227)));

        run.Summon(_lair, new MonsterSpawn(MassiveSlade, BossAt, IsBoss: true));
        run.Summon(_lair, Pack(165, (38, 38), (50, 38), (36, 46), (52, 46), (40, 50), (48, 50)));
    }

    public override void OnRoomCleared(IInstanceRun run, int room) => OpenWhenReady(run, room);

    public override void OnButtonUsed(IInstanceRun run, int room, int button) => OpenWhenReady(run, room);

    public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
    {
        if (vNum == MassiveSlade)
        {
            run.Succeed();
        }
    }

    public override void OnTimeout(IInstanceRun run) => run.Fail();

    private void OpenWhenReady(IInstanceRun run, int room)
    {
        if (room != _field || run.LockerLeft(_field) > 0 || run.IsPortalOpen(_field, _lair))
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

        run.UnlockPortal(_field, _lair);
        run.Message(Game18NConstString.ADoorHasOpened);
    }

    private static MonsterSpawn[] Pack(short vNum, params (short X, short Y)[] spots) =>
        Array.ConvertAll(spots, s => new MonsterSpawn(vNum, new Spot(s.X, s.Y)));
}

return new MassiveSladeRaid();
