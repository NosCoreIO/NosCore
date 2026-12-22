// The rooms, the start point, the farm's monsters, levers and portals and the loot follow a packet trace of
// the raid. The ten Gamecocks and the seven levers open the way to the Chicken King. The fight in his grounds
// follows that trace too: he jumps every fifteen seconds or so, laying four, seven or ten eggs around where he
// lands; packs of four chicks drop onto a player every eight seconds or so; and every two minutes a formation of
// chicks comes in with a call for reinforcements. The trace is one run, so how far those gaps vary, and which
// Gamecocks call for help and when, is only what that run showed.
public class ChickenKingRaid : BossRaidScript
{
    private const short ChickenKing = 388;
    private const short Gamecock = 387;
    private const short JumpyChicky = 384;
    private const short DancingChicky = 385;
    private const short GrumblyChicky = 386;
    private const short BirdsEgg = 390;
    private const short Eggy = 383;
    private const short Chick = 416;
    private const short LeverOff = 1000;
    private const short TeleportLeverOff = 1137;
    private const short TeleportLeverOn = 1138;
    private const short TeleportReach = 4;
    private static readonly short[] Landings = [462, 464, 465];

    private static readonly IMonster[][] Reinforcements =
    [
        Pack(JumpyChicky, (4, 17), (4, 19), (4, 21), (16, 6), (16, 31), (18, 6), (18, 31), (20, 6), (20, 31), (32, 17), (32, 19), (32, 21)),
        Pack(DancingChicky, (6, 13), (7, 27), (8, 11), (8, 28), (9, 29), (10, 9), (26, 7), (28, 8), (28, 30), (30, 9), (30, 29), (32, 28)),
        Pack(GrumblyChicky, (5, 15), (6, 24), (12, 31), (13, 8), (22, 6), (24, 31), (31, 13), (32, 24))
    ];

    private static readonly ItemPile[] Drops =
    [
        new(1092, 1, 1), new(1093, 1, 1), new(2035, 2, 1), new(2036, 2, 1), new(2039, 2, 1), new(2047, 2, 1),
        new(2048, 1, 1), new(2136, 1, 1), new(2170, 3, 1),
        .. Array.ConvertAll(
        [
            11427, 11233, 11700, 11568, 11339, 11668, 11047, 11851, 11128, 11955, 11038, 11158, 11172, 11939, 11445,
            11234, 11457, 11335, 11464, 11427, 11392, 11666, 11265, 11967, 11844, 11492, 11922, 11938, 11979, 11505
        ], gold => new ItemPile(1046, 1, gold))
    ];

    public ChickenKingRaid() : base(5, "raid-chicken-king", ChickenKing)
    {
        Levels(65, 99);
        Teams(5, 15);
        Requires(1195, 1);
        Clock(TimeSpan.FromMinutes(40));
        Start(88, 170);
        Objective(ObjectiveKind.KillMonster, Gamecock, 10);
        Objective(ObjectiveKind.UseObject, LeverOff, 7);
        Reward(4689, 1, randomRare: true);
        Reputation(1950);
        HudValue(25);
        Loot(10, Drops);

        var farm = Room(2551, 0, 1);
        var grounds = Room(2552, 0, 0);
        var (way, _) = farm.Connect(new Spot(84, 90), grounds, new Spot(17, 35));

        farm.ClearedAfterTargets(10)
            .Spawn(Pack(JumpyChicky, (96, 150), (91, 150), (90, 143), (89, 150), (87, 150), (83, 150), (81, 131), (79, 143), (78, 136), (77, 139), (63, 155), (62, 124), (61, 15), (60, 22), (60, 155), (59, 23), (59, 123), (58, 24), (57, 25), (57, 155), (56, 123), (54, 155), (53, 124), (43, 100), (40, 56), (38, 143), (38, 140), (37, 160), (36, 138), (35, 146), (34, 156), (33, 138), (32, 145), (31, 141), (30, 155), (29, 40), (29, 29), (28, 97), (26, 96), (25, 39), (24, 95), (24, 26), (23, 60), (22, 39), (19, 95), (177, 22), (176, 66), (176, 62), (175, 72), (175, 22), (173, 22), (17, 97), (17, 41), (163, 126), (163, 124), (162, 127), (161, 123), (160, 128), (160, 123), (16, 46), (159, 124), (158, 128), (158, 125), (157, 126), (155, 112), (154, 112), (153, 112), (152, 112), (15, 99), (15, 44), (147, 170), (147, 153), (143, 156), (141, 171), (138, 13), (138, 9), (136, 5), (111, 38), (111, 32), (11, 103), (109, 38), (109, 32), (107, 38), (107, 32), (105, 38), (105, 32), (103, 136), (102, 139), (101, 142), (100, 131), (10, 24), (7, 27), (5, 30)))
            .Spawn(Pack(DancingChicky, (76, 28), (76, 11), (75, 17), (71, 37), (70, 29), (66, 17), (66, 3), (65, 8), (64, 27), (63, 21), (62, 32), (60, 23), (60, 10), (59, 24), (58, 25), (5, 38), (44, 123), (43, 163), (43, 127), (41, 46), (40, 166), (4, 33), (39, 95), (38, 129), (38, 103), (33, 128), (31, 92), (3, 36), (21, 23), (18, 21), (177, 8), (175, 8), (174, 120), (173, 111), (173, 8), (168, 106), (163, 83), (162, 115), (159, 159), (159, 153), (158, 83), (156, 113), (156, 112), (153, 83), (153, 39), (153, 37), (153, 34), (153, 32), (153, 164), (152, 151), (150, 19), (149, 159), (147, 83), (145, 21), (144, 107), (143, 123), (142, 83), (140, 37), (140, 30), (14, 20), (136, 16), (135, 20), (135, 120), (135, 111), (130, 115), (13, 87), (128, 21), (121, 20), (115, 21), (111, 20), (11, 109)))
            .Spawn(Pack(GrumblyChicky, (61, 22), (57, 26), (35, 88), (34, 96), (29, 89), (174, 54), (172, 128), (171, 54), (171, 14), (171, 10), (169, 54), (166, 54), (162, 10), (162, 5), (161, 10), (155, 113), (154, 113), (153, 12), (153, 113), (152, 113), (151, 4), (148, 128), (139, 164), (137, 164), (135, 164), (133, 164), (132, 38), (132, 32), (130, 73), (130, 38), (130, 32), (128, 67), (128, 62), (128, 38), (128, 32), (126, 38), (126, 32), (124, 38), (124, 32), (108, 14), (108, 5), (106, 5), (106, 14), (104, 14), (104, 11), (104, 9), (104, 5), (102, 14), (102, 5), (100, 14), (100, 5)))
            .Spawn(
                GamecockAt(91, 131), GamecockAt(56, 145), GamecockAt(142, 116),
                GamecockAt(35, 92, Pack(DancingChicky, (34, 98), (38, 101), (39, 94), (35, 96), (30, 96))),
                GamecockAt(25, 44, Pack(DancingChicky, (37, 48), (34, 53), (42, 55), (40, 52), (34, 58))),
                GamecockAt(70, 22, Pack(GrumblyChicky, (73, 30), (69, 25), (66, 32))),
                GamecockAt(128, 11, Pack(GrumblyChicky, (126, 16), (119, 19), (120, 12))),
                GamecockAt(155, 67, Pack(Gamecock, (171, 74), (167, 70), (170, 73))),
                GamecockAt(118, 35, Pack(GrumblyChicky, (115, 40), (115, 40), (115, 40), (115, 40))),
                GamecockAt(145, 164, Pack(GrumblyChicky, (149, 162), (146, 167), (141, 172), (139, 162), (146, 166), (139, 168))));
        Gate(farm, way,
            farm.Lever(new Spot(102, 145)),
            farm.Lever(new Spot(50, 139)).OnUse(pulled => pulled.Spawn(Pack(JumpyChicky, (50, 141), (49, 139), (52, 137), (50, 140), (51, 141), (49, 137), (48, 141)))),
            farm.Lever(new Spot(21, 102)),
            farm.Lever(new Spot(13, 29)),
            farm.Lever(new Spot(151, 72)).OnUse(pulled => pulled.Spawn(Pack(JumpyChicky, (149, 70), (149, 73), (151, 72), (152, 72), (153, 73), (151, 71)))),
            farm.Lever(new Spot(162, 120)),
            farm.Lever(new Spot(154, 156)));
        TeleportLever(farm, new(22, 67), new(12, 93));
        TeleportLever(farm, new(23, 85), new(31, 58));
        TeleportLever(farm, new(37, 124), new(26, 116));
        TeleportLever(farm, new(76, 145), new(68, 140));
        TeleportLever(farm, new(77, 31), new(94, 30));
        TeleportLever(farm, new(81, 11), new(94, 11));
        TeleportLever(farm, new(96, 17), new(75, 24));
        TeleportLever(farm, new(128, 158), new(111, 85));
        TeleportLever(farm, new(142, 59), new(110, 36));
        TeleportLever(farm, new(156, 133), new(136, 149));
        TeleportLever(farm, new(168, 81), new(156, 100));
        TeleportLever(farm, new(170, 25), new(171, 33));

        grounds.ClearedAfter(1, ChickenKing)
            .Spawn(Monster(ChickenKing).At(19, 20).Boss());
        grounds.OnEnter(fight => fight
            .Every(TimeSpan.FromSeconds(15), from: TimeSpan.FromSeconds(6), spread: TimeSpan.FromSeconds(6), round: jump => jump
                .Jump(ChickenKing, 7, Landings, (landed, at) => landed
                    .Spawn(Monster(BirdsEgg).Around(at.X, at.Y, 24).CountOneOf(4, 7, 10).Hatches(TimeSpan.FromSeconds(7), Eggy))))
            .Every(TimeSpan.FromSeconds(8), from: TimeSpan.FromSeconds(3), spread: TimeSpan.FromSeconds(7), round: drop => drop
                .Spawn(Monster(Chick).OnAPlayer(1).Count(4)))
            .Every(TimeSpan.FromMinutes(2), from: TimeSpan.FromMinutes(3), round: (call, n) => call
                .SayToRoom(Game18NConstString.EnemiesReinforcements)
                .Spawn(Reinforcements[n % Reinforcements.Length])));
    }

    // A Gamecock the counter waits for; one with a call brings its pack in once half its HP is gone.
    private static IMonster GamecockAt(short x, short y, IMonster[]? called = null)
    {
        var gamecock = Monster(Gamecock).At(x, y).Target();
        return called == null ? gamecock : gamecock.OnHpBelow(50, hurt => hurt.Spawn(called));
    }

    // Sends whoever stands by it elsewhere in the farm, each time it is switched either way.
    private static void TeleportLever(IRoom farm, Spot at, Spot to) =>
        farm.Switch(at, TeleportLeverOff, TeleportLeverOn)
            .OnSwitchedOn(used => used.Teleport(at, TeleportReach, to))
            .OnSwitchedOff(used => used.Teleport(at, TeleportReach, to));
}

return new ChickenKingRaid();
