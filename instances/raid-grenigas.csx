// The rooms, the start point, the portals, the levers and the monsters follow a packet trace of
// the raid. Each of the two lava fields opens once its levers are pulled and its Fiery Giants are down.
public class GrenigasRaid : BossRaidScript
{
    private const short Grenigas = 1058;
    private const short FieryGiant = 1925;
    private const short LeverOff = 1135;
    private const short LeverOn = 1136;

    public GrenigasRaid() : base(15, "raid-grenigas", Grenigas)
    {
        Levels(85, 99);
        Teams(5, 15);
        Requires(5922, 1);
        Clock(TimeSpan.FromHours(2));
        Start(169, 182);
        Objective(ObjectiveKind.UseObject, LeverOff, 5);
        HudValue(25);
        Reward(4698, 1, randomRare: true);
        Reputation(2700);

        var path = Room(2537, 0, 2);
        var way = Room(2538, 0, 1);
        var temple = Room(2539, 0, 0);
        var pathToWay = path.Portal(new Spot(17, 21), way, new Spot(13, 187));
        var wayToTemple = way.Portal(new Spot(48, 10), temple, new Spot(50, 89));

        path.ClearedAfter(2, FieryGiant)
            .Spawn(Pack(FieryGiant, (79, 44), (120, 145)))
            .Spawn(Pack(1909, (77, 41)))
            .Spawn(Pack(1910, (83, 45), (81, 76), (79, 132), (74, 47), (65, 145), (63, 54), (47, 139), (41, 34), (37, 47), (159, 115), (155, 107), (153, 161), (150, 60), (149, 150), (148, 43), (138, 47), (138, 39), (133, 56), (120, 141), (119, 126), (116, 154), (114, 144), (104, 46)))
            .Spawn(Pack(1911, (97, 146), (87, 109), (86, 39), (84, 55), (72, 143), (71, 61), (71, 138), (54, 153), (52, 81), (45, 72), (44, 51), (43, 122), (37, 105), (34, 77), (34, 157), (159, 131), (155, 93), (152, 86), (146, 124), (129, 145), (122, 150), (119, 41), (103, 134)))
            .Spawn(Pack(1920, (93, 118), (84, 140), (81, 90), (46, 163), (42, 58), (41, 65), (40, 153), (39, 114), (38, 162), (160, 143), (159, 103), (149, 28), (145, 54), (145, 159), (143, 75), (143, 33), (113, 108), (103, 59)));
        QuietGate(path, pathToWay,
            path.Lever(new Spot(41, 162), LeverOff, LeverOn),
            path.Lever(new Spot(147, 31), LeverOff, LeverOn));

        way.ClearedAfter(3, FieryGiant)
            .Spawn(Pack(FieryGiant, (89, 33), (87, 123), (133, 72)))
            .Spawn(Pack(1911, (94, 23), (79, 141), (86, 118), (77, 141), (66, 154), (60, 31), (34, 81), (36, 79), (156, 165), (169, 27), (163, 170), (162, 89), (161, 166), (160, 153), (167, 36), (133, 68), (110, 48), (101, 137), (102, 68)))
            .Spawn(Pack(1913, (91, 36)))
            .Spawn(Pack(1918, (93, 45), (79, 36), (84, 122), (68, 158), (45, 89), (31, 147), (32, 93), (38, 80), (165, 33), (163, 116), (161, 44), (144, 73), (149, 90), (145, 80), (134, 76), (131, 164), (125, 153), (110, 53), (100, 39)))
            .Spawn(Pack(1919, (87, 125), (84, 36), (79, 114), (73, 152), (72, 108), (61, 142), (37, 82), (38, 75), (31, 77), (30, 146), (172, 32), (165, 123), (165, 164), (164, 27), (162, 171), (165, 42), (150, 94), (158, 37), (121, 142), (133, 72), (122, 69), (119, 161)))
            .Spawn(Pack(1920, (91, 127), (78, 28), (91, 29), (64, 128), (32, 118), (167, 36), (159, 170), (146, 103)));
        QuietGate(way, wayToTemple,
            way.Lever(new Spot(34, 75), LeverOff, LeverOn),
            way.Lever(new Spot(167, 30), LeverOff, LeverOn),
            way.Lever(new Spot(165, 168), LeverOff, LeverOn));

        temple.Spawn(Monster(Grenigas).At(42, 56).Boss())
            .Spawn(Pack(1054, (51, 49)))
            .Spawn(Pack(2018, (47, 84), (31, 85), (64, 61), (64, 39), (63, 75)));
    }
}

return new GrenigasRaid();
