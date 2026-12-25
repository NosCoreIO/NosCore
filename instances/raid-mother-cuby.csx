using System.Linq;

// The rooms, the start point, the monsters, the levers, the portals and the loot follow packet traces of the
// raid. The eleven Cubies and the three levers open the way to Mother Cuby. The field's trace is one fast run,
// so the Cubies' half-HP calls and the reach of the teleport levers are not confirmed by it. The one trace of a
// whole fight with her ends after 85 seconds and two waves, so the waves after those repeat the second.
public class MotherCubyRaid : BossRaidScript
{
    private const short MotherCuby = 282;
    private const short Cuby = 283;
    private const short WeakRedJelly = 167;
    private const short LeverOff = 1135;
    private const short LeverOn = 1136;
    private const short TeleportLeverOff = 1137;
    private const short TeleportLeverOn = 1138;
    private const short TeleportReach = 4;
    // A square left alone would otherwise fill with a wave every 30 seconds for the whole raid.
    private const int MostMonstersInSquare = 100;

    private static readonly IMonster[] JellyWave =
    [
        .. Pack(WeakRedJelly, (11, 12), (11, 9), (4, 10), (6, 12), (6, 9), (7, 8), (8, 10), (9, 6)),
        .. Pack(168, (4, 47), (4, 47), (4, 47), (6, 49), (8, 45), (8, 45), (8, 50), (10, 47), (11, 51), (12, 49)),
        .. Pack(169, (42, 49), (43, 51), (44, 44), (45, 48), (47, 46), (49, 44), (49, 47)),
        .. Pack(170, (41, 8), (42, 4), (43, 7), (45, 5), (46, 9), (46, 12), (48, 8))
    ];

    // Joins the jellies from the second wave on.
    private static readonly IMonster[] LaterWave =
        [.. JellyWave, .. Pack(103, (19, 25), (20, 29), (22, 22), (23, 33), (26, 20), (27, 33), (30, 22), (31, 27), (31, 31))];

    private static readonly int[] GoldPiles =
    [
        1663, 1966, 1976, 1943, 1215, 1207, 1421, 1922, 1344, 1025, 1324, 1356, 1913, 1233, 1229,
        1305, 1469, 1219, 1162, 1400, 1542, 1166, 1631, 1394, 1488, 1381, 1524, 1760, 1635, 1964
    ];

    private static readonly ItemPile[] Drops =
    [
        new(1011, 2, 1), new(1029, 1, 1), new(13259, 2, 1), new(2035, 1, 1), new(2039, 1, 1), new(2040, 1, 1),
        new(2043, 1, 1), new(2044, 2, 1), new(2047, 2, 1), new(2135, 2, 1), new(2170, 1, 1),
        .. Array.ConvertAll(GoldPiles, gold => new ItemPile(1046, 1, gold))
    ];

    public MotherCubyRaid() : base(0, "raid-mother-cuby", MotherCuby)
    {
        Levels(30, 49);
        Teams(5, 15);
        Requires(1127, 1);
        Clock(TimeSpan.FromMinutes(40));
        Start(77, 167);
        Objective(ObjectiveKind.KillMonster, Cuby, 11);
        Objective(ObjectiveKind.UseObject, LeverOff, 3);
        Reward(4684, 1, randomRare: true);
        HelperReward(2320, 1);
        Reputation(900);
        HudValue(25);
        Loot(10, Drops);

        var field = Room(2511, 0, 1);
        var square = Room(2512, 0, 0);
        var (way, _) = field.Connect(new Spot(154, 11), square, new Spot(26, 40));

        field.ClearedAfterTargets(11)
            .Spawn(Pack(82, (16, 45), (16, 35), (15, 32), (14, 38), (14, 24), (13, 47), (13, 42), (12, 32), (11, 35), (11, 27), (10, 45)))
            .Spawn(Pack(48, (64, 99), (61, 91), (58, 100), (57, 91), (52, 99), (52, 91), (46, 91), (45, 98), (41, 91), (39, 98), (34, 99), (32, 91)))
            .Spawn(Pack(4, (147, 82), (147, 80), (146, 88), (146, 84), (143, 88), (143, 79), (141, 90), (139, 87), (139, 78), (138, 83), (138, 80), (135, 83), (38, 166), (37, 156), (36, 160), (34, 163), (32, 166), (27, 167), (21, 166), (20, 162), (15, 166), (14, 161)))
            .Spawn(Pack(340, (142, 118), (141, 118), (140, 118), (139, 118), (138, 118), (137, 118), (135, 118), (134, 118), (133, 118), (132, 118), (130, 118)))
            .Spawn(Pack(271, (57, 37), (41, 37)))
            .Spawn(Pack(208, (156, 20), (155, 18), (154, 21), (153, 17), (152, 21), (151, 17), (150, 19), (129, 28), (107, 26)))
            .Spawn(Pack(17, (26, 130), (25, 117), (22, 135), (21, 123), (21, 108)))
            .Spawn(Pack(14, (108, 81), (106, 87), (105, 92), (104, 96), (104, 82), (102, 92), (101, 89), (70, 15), (66, 18), (45, 15), (37, 22), (36, 18), (32, 14)))
            .Spawn(Pack(11, (26, 135), (24, 124), (24, 111), (23, 130), (21, 117), (21, 104)))
            .Spawn(Pack(104, (28, 71), (27, 73), (26, 72), (24, 154)))
            .Spawn(Pack(103, (76, 18), (75, 14), (67, 23), (57, 11)))
            .Spawn(Pack(100, (133, 159), (122, 159), (116, 156), (113, 150), (112, 146), (110, 157), (110, 153), (109, 78), (108, 149), (107, 84), (107, 75), (105, 77), (103, 73), (102, 86)))
            .Spawn(Pack(13, (161, 155), (161, 150), (160, 159), (160, 148), (153, 160), (153, 156), (153, 150)))
            .Spawn(Pack(7, (83, 12), (81, 16), (79, 21), (57, 19), (57, 14), (54, 55), (54, 53), (54, 51), (54, 49), (45, 19), (41, 14), (157, 59), (155, 52), (155, 47)))
            .Spawn(Pack(Cuby, (82, 118), (52, 16), (26, 33), (158, 48), (153, 19), (142, 84), (137, 59), (136, 153)).Select(cuby => cuby.Target()).ToArray())
            .Spawn(
                CubyCalling(32, 95, Pack(40, (51, 99), (44, 99), (42, 96), (42, 96), (45, 99), (42, 96), (42, 96), (42, 96), (42, 96), (42, 96), (42, 96), (42, 96), (42, 96))),
                Monster(Cuby).At(20, 154).Target(),
                CubyCalling(108, 6, [.. Pack(45, (117, 13), (122, 12), (118, 13), (115, 9), (119, 15), (115, 9), (122, 11), (115, 9), (119, 10), (115, 17)), .. Pack(36, (118, 13), (117, 12))]));
        Gate(field, way,
            field.Lever(new Spot(79, 107), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(37, (78, 108), (78, 108), (78, 109), (79, 108), (79, 105), (81, 105), (80, 108), (81, 106), (78, 108), (79, 108), (77, 107), (79, 109), (80, 105), (78, 108), (77, 107), (79, 106), (81, 109), (81, 107), (79, 107), (78, 109), (78, 105), (78, 109), (79, 107), (80, 106), (81, 109), (81, 108), (80, 109), (78, 105), (78, 108), (80, 106)))),
            field.Lever(new Spot(41, 70), LeverOff, LeverOn),
            field.Lever(new Spot(26, 162), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(100, (53, 97), (57, 93), (42, 98), (48, 98), (40, 96), (47, 95), (35, 95), (42, 93), (39, 97), (53, 98), (41, 94), (52, 96), (63, 96), (55, 94), (42, 98), (40, 94), (49, 93), (33, 95), (54, 95), (64, 93)))));
        TeleportLever(field, new(86, 15), new(132, 152));
        TeleportLever(field, new(109, 139), new(82, 22));

        square.ClearedAfter(1, MotherCuby)
            .Spawn(Monster(MotherCuby).At(26, 28).Boss())
            .Spawn(Monster(WeakRedJelly).At(7, 8))
            .OnEnter(fight => fight.Every(TimeSpan.FromSeconds(30), (wave, n) => wave
                .IfFewerMonstersThan(MostMonstersInSquare, room => room
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(n == 0 ? JellyWave : LaterWave))));
    }

    // A Cuby the counter waits for, which calls its pack once half its HP is gone.
    private static IMonster CubyCalling(short x, short y, IMonster[] called) =>
        Monster(Cuby).At(x, y).Target().OnHpBelow(50, hurt => hurt.Spawn(called));

    // Sends whoever stands by it elsewhere in the field as it is pulled.
    private static void TeleportLever(IRoom field, Spot at, Spot to) =>
        field.Lever(at, TeleportLeverOff, TeleportLeverOn).OnUse(used => used.Teleport(at, TeleportReach, to));
}

return new MotherCubyRaid();
