// The rooms, the start point, the boss door and the first room's monsters follow a packet trace
// of the raid.
// Players come into the boss room on a random cell, and each wave of guards lands on random cells.
public class CalvinaRaid : Act4BossRaidScript
{
    private static readonly short[] GuardVNums = [770, 770, 770, 771, 771, 771];

    public CalvinaRaid()
        : base(3, "act4-calvina", 139, 140, new Spot(26, 7), new Spot(201, 93), 629, new Spot(26, 25), 942)
    {
    }

    protected override void SummonEntrance(IInstanceRun run)
    {
        run.Summon(Entrance, Pack(625, (8, 72), (23, 67), (37, 83), (58, 120), (69, 11), (70, 52), (79, 19), (90, 113), (91, 120), (93, 125), (112, 90), (114, 9), (144, 67), (156, 75), (172, 130), (181, 24), (182, 60), (200, 23)));
        run.Summon(Entrance, Pack(626, (6, 77), (31, 69), (48, 38), (49, 89), (53, 30), (74, 13), (74, 104), (80, 106), (98, 25), (124, 33), (138, 126), (141, 63), (153, 43), (179, 8), (180, 55), (182, 60), (189, 43), (197, 78)));
        run.Summon(Entrance, Pack(627, (18, 123), (22, 75), (36, 104), (46, 49), (58, 86), (71, 24), (77, 57), (87, 122), (105, 28), (123, 57), (123, 100), (161, 83), (173, 16), (175, 40), (180, 123)));
        run.Summon(Entrance, Pack(628, (10, 34), (14, 66), (28, 69), (30, 107), (35, 109), (41, 57), (56, 19), (59, 18), (59, 79), (74, 23), (90, 103), (104, 15), (120, 92), (120, 106), (127, 63), (163, 45), (166, 38), (168, 117), (172, 58), (176, 11), (181, 133), (185, 37), (192, 14)));
    }

    protected override Spot LairEntry(IInstanceRun run) => run.RandomCell(Lair);

    protected override MonsterSpawn[] Guards(IInstanceRun run) =>
        Array.ConvertAll(GuardVNums, vNum => new MonsterSpawn(vNum, run.RandomCell(Lair)));
}

return new CalvinaRaid();
