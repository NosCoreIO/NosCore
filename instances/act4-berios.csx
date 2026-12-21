// The rooms, the start point, the boss door and the first room's monsters follow a packet trace
// of the raid.
// Players come into the boss room on a random cell, and each wave of guards lands on random cells.
public class BeriosRaid : Act4BossRaidScript
{
    private static readonly short[] GuardVNums = [780, 781, 782, 782, 783, 783];

    public BeriosRaid()
        : base(4, "act4-berios", 141, 142, new Spot(17, 17), new Spot(188, 97), 624, new Spot(30, 28), 999)
    {
    }

    protected override void SummonEntrance(IInstanceRun run)
    {
        run.Summon(Entrance, Pack(617, (10, 146), (13, 60), (22, 103), (26, 82), (31, 111), (35, 141), (38, 100), (40, 33), (49, 83), (52, 135), (60, 141), (62, 35), (63, 143), (64, 143), (65, 78), (65, 78), (70, 69), (76, 155), (80, 78), (82, 117), (82, 177), (82, 177), (84, 9), (84, 18), (84, 18), (85, 158), (87, 58), (87, 167), (93, 51), (98, 141), (100, 95), (111, 109), (113, 87), (123, 159), (128, 33), (131, 85), (132, 56), (146, 151), (149, 27), (158, 148), (164, 157), (167, 63), (168, 43)));
        run.Summon(Entrance, Pack(618, (15, 176), (29, 175), (40, 58), (42, 116), (51, 66), (57, 125), (71, 164), (75, 38), (89, 72), (98, 115), (107, 122), (108, 112), (118, 23), (126, 150), (144, 20), (151, 77), (153, 30), (162, 41), (164, 167), (175, 132)));
        run.Summon(Entrance, Pack(619, (25, 106), (32, 176), (44, 142), (48, 78), (49, 159), (60, 61), (79, 47), (88, 141), (89, 13), (89, 91), (89, 105), (93, 174), (97, 11), (102, 132), (103, 93), (127, 94), (145, 64), (163, 64), (168, 122), (173, 147)));
        run.Summon(Entrance, Pack(620, (17, 110), (30, 150), (35, 145), (62, 46), (73, 24), (74, 86), (75, 10), (101, 130)));
    }

    protected override Spot LairEntry(IInstanceRun run) => run.RandomCell(Lair);

    protected override MonsterSpawn[] Guards(IInstanceRun run) =>
        Array.ConvertAll(GuardVNums, vNum => new MonsterSpawn(vNum, run.RandomCell(Lair)));
}

return new BeriosRaid();
