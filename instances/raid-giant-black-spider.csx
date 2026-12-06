// No packet trace of this raid exists yet, so the layout is NosCore's own: the monsters are the ones the raid is
// known to hold, spread over the field's walkable cells, with the start, the levers and the boss door far apart.
// Ten marked Soldier Spiders and four levers open the Giant Black Spider's room. A trace should
// replace every position here.
public class GiantBlackSpiderRaid : InstanceScript
{
    private const short GiantBlackSpider = 289;
    private const short SoldierSpider = 163;
    private const short LeverOff = 1135;
    private const short LeverOn = 1136;
    private const short TargetCount = 10;
    private static readonly Spot BossAt = new(34, 30);
    private static readonly Spot FieldDoor = new(56, 37);
    private static readonly Spot LairDoor = new(34, 52);

    private static readonly Spot[] Levers = [new(174, 28), new(20, 169), new(78, 71), new(85, 11)];

    private static readonly Spot[] Targets =
    [
        new(172, 88), new(9, 123), new(135, 6), new(169, 171), new(101, 103), new(13, 8), new(129, 143), new(54, 144), new(28, 76), new(129, 63)
    ];

    private readonly int _field;
    private readonly int _lair;

    public GiantBlackSpiderRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(3, "raid-giant-black-spider", "raid-giant-black-spider")
            .ForLevels(60, 79)
            .ForTeams(5, 15)
            .Requiring(1130, 1)
            .StartingAt(88, 176)
            .WithRoom(2531, out _field, 0, 1)
            .WithRoom(2532, out _lair, 0, 0)
            .WithObjective(ObjectiveKind.KillMonster, SoldierSpider, TargetCount)
            .WithObjective(ObjectiveKind.UseObject, LeverOff, (short)Levers.Length)
            .WithReward(4687, 1)
            .WithReputation(1800)
            .WithRaidHudValue(25)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.StartClock(TimeSpan.FromHours(2));
        run.SpawnPortal(_field, FieldDoor, _lair, LairDoor);
        run.SpawnPortal(_lair, LairDoor, _field, FieldDoor);
        run.SetTargetLocker(_field, TargetCount);
        run.SetMonsterLocker(_lair, 1, GiantBlackSpider);
        for (var i = 0; i < Levers.Length; i++)
        {
            run.PlaceButton(_field, i + 1, Levers[i], LeverOff, LeverOn);
        }

        run.Summon(_field, Array.ConvertAll(Targets, at => new MonsterSpawn(SoldierSpider, at, IsTarget: true)));
        run.Summon(_field, Pack(214, (46, 36), (48, 35), (50, 33), (46, 34), (45, 32), (45, 35)));
        run.Summon(_field, Pack(216, (58, 100), (61, 98), (57, 98), (53, 101), (57, 100), (53, 99)));
        run.Summon(_field, Pack(218, (99, 41), (102, 41), (103, 41), (98, 41), (104, 41), (105, 41)));
        run.Summon(_field, Pack(219, (143, 107), (147, 107), (143, 106), (147, 106), (148, 106)));
        run.Summon(_field, Pack(220, (86, 136), (84, 134), (86, 134)));
        run.Summon(_field, Pack(222, (176, 124), (173, 122)));
        run.Summon(_field, Pack(224, (17, 52), (14, 47), (14, 52), (14, 53), (13, 50), (17, 51)));
        run.Summon(_field, Pack(225, (156, 50), (156, 45), (155, 52), (155, 45), (155, 50)));
        run.Summon(_field, Pack(228, (117, 170), (120, 171), (116, 169), (116, 170), (119, 170)));
        run.Summon(_field, Pack(252, (33, 107), (30, 108), (30, 107), (33, 114), (32, 112)));
        run.Summon(_field, Pack(254, (116, 88), (123, 88), (115, 88), (117, 87), (122, 88)));
        run.Summon(_field, Pack(257, (66, 51), (62, 51), (63, 51), (59, 53), (64, 51)));
        run.Summon(_field, Pack(261, (150, 77), (145, 77), (146, 77), (152, 78)));
        run.Summon(_field, Pack(262, (151, 156), (150, 156), (151, 159), (150, 161)));
        run.Summon(_field, Pack(263, (118, 23), (115, 23), (116, 23), (122, 23), (117, 23)));
        run.Summon(_field, Pack(264, (61, 165), (64, 165), (63, 165), (69, 165)));
        run.Summon(_field, Pack(268, (137, 40), (137, 36), (136, 33), (137, 39)));
        run.Summon(_field, Pack(273, (38, 17), (33, 16), (37, 18), (30, 16), (34, 17)));
        run.Summon(_field, Pack(276, (72, 117), (72, 111)));
        run.Summon(_field, Pack(277, (161, 7), (163, 8)));
        run.Summon(_field, Pack(293, (118, 127), (119, 128), (115, 128), (117, 128), (118, 128)));
        run.Summon(_field, Pack(171, (72, 33), (72, 30)));
        run.Summon(_field, Pack(214, (54, 72), (46, 71), (52, 71), (47, 69), (47, 70), (50, 71)));
        run.Summon(_field, Pack(216, (62, 15), (58, 14), (56, 15), (59, 14), (58, 16), (58, 13)));
        run.Summon(_field, Pack(218, (11, 149), (8, 148), (8, 150), (9, 147), (9, 151), (9, 149)));
        run.Summon(_field, Pack(224, (151, 133), (151, 126), (150, 128), (150, 132), (151, 130), (150, 130)));
        run.Summon(_field, Pack(252, (34, 135), (37, 135), (37, 132), (33, 133), (33, 132)));
        run.Summon(_field, Pack(263, (106, 5), (111, 5), (110, 5), (112, 5), (109, 5)));

        run.Summon(_lair, new MonsterSpawn(GiantBlackSpider, BossAt, IsBoss: true));
        run.Summon(_lair, Pack(293, (28, 26), (40, 26), (26, 34), (42, 34), (30, 40), (38, 40)));
    }

    public override void OnRoomCleared(IInstanceRun run, int room) => OpenWhenReady(run, room);

    public override void OnButtonUsed(IInstanceRun run, int room, int button) => OpenWhenReady(run, room);

    public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
    {
        if (vNum == GiantBlackSpider)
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

return new GiantBlackSpiderRaid();
