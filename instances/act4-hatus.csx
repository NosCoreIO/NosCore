// The rooms, the start point, the boss door and the first room's monsters follow a packet trace
// of the raid.
public class HatusRaid : Act4BossRaidScript
{
    private static readonly MonsterSpawn[] GuardSpots =
    [
        new MonsterSpawn(575, new Spot(20, 22)),
        new MonsterSpawn(575, new Spot(22, 25)),
        new MonsterSpawn(575, new Spot(31, 29)),
        new MonsterSpawn(575, new Spot(36, 30)),
        new MonsterSpawn(575, new Spot(42, 29)),
        new MonsterSpawn(575, new Spot(48, 27))
    ];

    public HatusRaid()
        : base(2, "act4-hatus", 137, 138, new Spot(14, 6), new Spot(37, 157), 577, new Spot(36, 18), 185)
    {
    }

    protected override void SummonEntrance(IInstanceRun run)
    {
        run.Summon(Entrance, Pack(573, (22, 99), (36, 153), (42, 94), (53, 7), (59, 29), (83, 124), (85, 17), (87, 121), (90, 13), (95, 139), (101, 19), (107, 116), (119, 156), (126, 154), (146, 73), (147, 135), (150, 83), (154, 32), (156, 14), (156, 21), (158, 87), (164, 139)));
        run.Summon(Entrance, Pack(574, (26, 129), (45, 143), (53, 23), (59, 8), (82, 112), (83, 129), (101, 122), (102, 52), (104, 38), (107, 42), (111, 53), (113, 19), (114, 96), (118, 149), (124, 151), (130, 143), (133, 156), (136, 144), (144, 16), (151, 41), (157, 74), (170, 88)));
        run.Summon(Entrance, Pack(576, (24, 82), (34, 120), (41, 146), (65, 132), (74, 125), (75, 20), (94, 112), (95, 25), (100, 130), (105, 78), (106, 99), (115, 108), (119, 103), (125, 29), (128, 158), (137, 89), (139, 10), (145, 9), (147, 144), (153, 141), (156, 134), (167, 35)));
    }

    protected override Spot LairEntry(IInstanceRun run) => new Spot(35, 59);

    protected override MonsterSpawn[] Guards(IInstanceRun run) => GuardSpots;
}

return new HatusRaid();
