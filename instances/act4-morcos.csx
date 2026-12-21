// The rooms, the start point, the boss door and the first room's monsters follow a packet trace
// of the raid.
public class MorcosRaid : Act4BossRaidScript
{
    private static readonly MonsterSpawn[] GuardSpots =
    [
        new MonsterSpawn(561, new Spot(37, 25)),
        new MonsterSpawn(561, new Spot(49, 35)),
        new MonsterSpawn(561, new Spot(63, 24)),
        new MonsterSpawn(562, new Spot(41, 33)),
        new MonsterSpawn(562, new Spot(56, 34)),
        new MonsterSpawn(562, new Spot(67, 24))
    ];

    public MorcosRaid()
        : base(1, "act4-morcos", 135, 136, new Spot(40, 177), new Spot(151, 45), 563, new Spot(56, 11), 882)
    {
    }

    protected override void SummonEntrance(IInstanceRun run)
    {
        run.Summon(Entrance, Pack(559, (30, 127), (34, 46), (34, 131), (35, 125), (36, 116), (42, 139), (44, 98), (46, 95), (52, 78), (53, 37), (61, 24), (67, 33), (77, 87), (83, 39), (88, 59), (91, 60), (98, 141), (106, 51), (112, 45), (112, 48), (113, 44), (113, 158), (115, 97), (119, 42), (121, 140), (131, 61), (133, 41), (136, 83), (139, 94), (144, 123), (147, 125), (150, 142), (154, 155), (159, 151), (163, 127), (166, 134)));
        run.Summon(Entrance, Pack(560, (17, 105), (28, 69), (31, 116), (34, 42), (37, 151), (44, 11), (45, 108), (46, 74), (50, 151), (54, 126), (65, 56), (70, 40), (75, 94), (78, 21), (85, 60), (99, 53), (103, 73), (113, 106), (115, 40), (124, 162), (131, 159), (133, 144), (134, 94), (136, 146), (137, 97), (140, 93), (146, 90), (148, 87), (150, 158), (158, 93), (160, 159), (167, 149)));
    }

    protected override Spot LairEntry(IInstanceRun run) => new Spot(55, 80);

    protected override MonsterSpawn[] Guards(IInstanceRun run) => GuardSpots;
}

return new MorcosRaid();
