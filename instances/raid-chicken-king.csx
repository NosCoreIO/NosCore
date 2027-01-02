// The rooms, the start point, the farm's monsters, levers and portals and the loot follow a packet trace of
// the raid. The ten Gamecocks and the seven levers open the way to the Chicken King. The fight in his grounds
// follows that trace too: his three strikes are each announced, then he jumps, lands with the blow and lays the eggs,
// half of them more than eight cells away; and four formations come in with a call for reinforcements. No fight
// in the traces lasted past eleven minutes, so whether more would follow is not known. Nobody pulled the farm's
// other six teleport levers, at (66, 144), (92, 35), (110, 89), (148, 146), (162, 101) and (170, 38): where they
// lead is not known, so they are not placed.
public class ChickenKingRaid : BossRaidScript
{
    private const short ChickenKing = 388;
    private const short Gamecock = 387;
    private const short JumpyChicky = 384;
    private const short DancingChicky = 385;
    private const short GrumblyChicky = 386;
    private const short LeverOff = 1000;

    // The farm's own chickens are tougher than their kind. The packs a Gamecock calls and the King's are not.
    private const int FarmChickyHp = 900;
    private const int FarmGamecockHp = 3200;
    private const short CallReach = 10;
    private const short LeverReach = 2;
    private const short EggSpread = 11;
    private const short JumpReach = 7;
    private static readonly short[] Landings = [462, 464, 465];

    private static readonly (int Minute, IMonster[] Pack)[] Reinforcements =
    [
        (3, Pack(JumpyChicky, (4, 17), (4, 19), (4, 21), (16, 6), (16, 31), (18, 6), (18, 31), (20, 6), (20, 31), (32, 17), (32, 19), (32, 21))),
        (5, Pack(DancingChicky, (6, 13), (7, 27), (8, 11), (8, 28), (9, 29), (10, 9), (26, 7), (28, 8), (28, 30), (30, 9), (30, 29), (32, 28))),
        (7, Pack(GrumblyChicky, (5, 15), (6, 24), (12, 31), (13, 8), (22, 6), (24, 31), (31, 13), (32, 24))),
        (10, Pack(Gamecock, (11, 17), (14, 23), (18, 13), (23, 23), (25, 17)))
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
        Loot(null, 11000, 12000);

        var farm = Room(2551, 0, 1);
        var grounds = BossRoom(2552, 0, 0);
        var (way, _) = farm.Connect(new Spot(84, 90), grounds, new Spot(17, 35));

        farm.ClearedAfterTargets(10)
            .Spawn(FarmPack(JumpyChicky, (96, 150), (91, 150), (90, 143), (89, 150), (87, 150), (83, 150), (81, 131), (79, 143), (78, 136), (77, 139), (63, 155), (62, 124), (61, 15), (60, 22), (60, 155), (59, 23), (59, 123), (58, 24), (57, 25), (57, 155), (56, 123), (54, 155), (53, 124), (43, 100), (40, 56), (38, 143), (38, 140), (37, 160), (36, 138), (35, 146), (34, 156), (33, 138), (32, 145), (31, 141), (30, 155), (29, 40), (29, 29), (28, 97), (26, 96), (25, 39), (24, 95), (24, 26), (23, 60), (22, 39), (19, 95), (177, 22), (176, 66), (176, 62), (175, 72), (175, 22), (173, 22), (17, 97), (17, 41), (163, 126), (163, 124), (162, 127), (161, 123), (160, 128), (160, 123), (16, 46), (159, 124), (158, 128), (158, 125), (157, 126), (155, 112), (154, 112), (153, 112), (152, 112), (15, 99), (15, 44), (147, 170), (147, 153), (143, 156), (141, 171), (138, 13), (138, 9), (136, 5), (111, 38), (111, 32), (11, 103), (109, 38), (109, 32), (107, 38), (107, 32), (105, 38), (105, 32), (103, 136), (102, 139), (101, 142), (100, 131), (10, 24), (7, 27), (5, 30)))
            .Spawn(FarmPack(DancingChicky, (76, 28), (76, 11), (75, 17), (71, 37), (70, 29), (66, 17), (66, 3), (65, 8), (64, 27), (63, 21), (62, 32), (60, 23), (60, 10), (59, 24), (58, 25), (5, 38), (44, 123), (43, 163), (43, 127), (41, 46), (40, 166), (4, 33), (39, 95), (38, 129), (38, 103), (33, 128), (31, 92), (3, 36), (21, 23), (18, 21), (177, 8), (175, 8), (174, 120), (173, 111), (173, 8), (168, 106), (163, 83), (162, 115), (159, 159), (159, 153), (158, 83), (156, 113), (156, 112), (153, 83), (153, 39), (153, 37), (153, 34), (153, 32), (153, 164), (152, 151), (150, 19), (149, 159), (147, 83), (145, 21), (144, 107), (143, 123), (142, 83), (140, 37), (140, 30), (14, 20), (136, 16), (135, 20), (135, 120), (135, 111), (130, 115), (13, 87), (128, 21), (121, 20), (115, 21), (111, 20), (11, 109)))
            .Spawn(FarmPack(GrumblyChicky, (61, 22), (57, 26), (35, 88), (34, 96), (29, 89), (174, 54), (172, 128), (171, 54), (171, 14), (171, 10), (169, 54), (166, 54), (162, 10), (162, 5), (161, 10), (155, 113), (154, 113), (153, 12), (153, 113), (152, 113), (151, 4), (148, 128), (139, 164), (137, 164), (135, 164), (133, 164), (132, 38), (132, 32), (130, 73), (130, 38), (130, 32), (128, 67), (128, 62), (128, 38), (128, 32), (126, 38), (126, 32), (124, 38), (124, 32), (108, 14), (108, 5), (106, 5), (106, 14), (104, 14), (104, 11), (104, 9), (104, 5), (102, 14), (102, 5), (100, 14), (100, 5)))
            .Spawn(
                GamecockAt(91, 131), GamecockAt(56, 145), GamecockAt(142, 116),
                GamecockAt(35, 92, Monster(DancingChicky).Count(5)),
                GamecockAt(25, 44, Monster(DancingChicky).Count(5)),
                GamecockAt(70, 22, Monster(GrumblyChicky).Count(3)),
                GamecockAt(128, 11, Monster(GrumblyChicky).Count(3)),
                GamecockAt(155, 67, Monster(Gamecock).Count(3)),
                GamecockAt(118, 35, Monster(GrumblyChicky).Count(4)),
                GamecockAt(145, 164, Monster(GrumblyChicky).Count(6)));
        Gate(farm, way,
            farm.Lever(new Spot(102, 145)),
            LeverWithPack(farm, 50, 139, 7),
            farm.Lever(new Spot(21, 102)),
            farm.Lever(new Spot(13, 29)),
            LeverWithPack(farm, 151, 72, 6),
            farm.Lever(new Spot(162, 120)),
            farm.Lever(new Spot(154, 156)));
        TeleportLever(farm, new(22, 67), new(12, 93));
        TeleportLever(farm, new(23, 85), new(31, 58));
        TeleportLever(farm, new(31, 114), new(43, 146));
        TeleportLever(farm, new(37, 124), new(26, 116));
        TeleportLever(farm, new(76, 145), new(68, 140));
        TeleportLever(farm, new(77, 31), new(94, 30));
        TeleportLever(farm, new(81, 11), new(94, 11));
        TeleportLever(farm, new(96, 17), new(75, 24));
        TeleportLever(farm, new(128, 158), new(111, 85));
        TeleportLever(farm, new(142, 59), new(110, 36));
        TeleportLever(farm, new(149, 42), new(148, 63));
        TeleportLever(farm, new(156, 133), new(136, 149));
        TeleportLever(farm, new(168, 81), new(156, 100));
        TeleportLever(farm, new(170, 25), new(171, 33));

        grounds.Spawn(Monster(ChickenKing).At(19, 20).Boss().SummonsWithin(EggSpread).JumpsWith(JumpReach, Landings));
        grounds.OnEnter(fight =>
        {
            foreach (var (minute, pack) in Reinforcements)
            {
                fight.After(TimeSpan.FromMinutes(minute), call => call
                    .SayToRoom(Game18NConstString.EnemiesReinforcements)
                    .Spawn(pack));
            }
        });
    }

    private static IMonster[] FarmPack(short vNum, params (short X, short Y)[] cells) =>
        Array.ConvertAll(Pack(vNum, cells), chicky => chicky.Level(1, FarmChickyHp));

    private static IButton LeverWithPack(IRoom farm, short x, short y, int chickies) =>
        farm.Lever(new Spot(x, y)).OnUse(pulled => pulled
            .Spawn(Monster(JumpyChicky).Count(chickies).Level(1, FarmChickyHp).Around(x, y, LeverReach)));

    // A Gamecock the counter waits for; one with a call brings its pack in around itself once half its HP is gone.
    private static IMonster GamecockAt(short x, short y, IMonster? called = null)
    {
        var gamecock = Monster(Gamecock).At(x, y).Target().Level(1, FarmGamecockHp);
        return called == null ? gamecock : gamecock.OnHpBelow(50, (hurt, at) => hurt.Spawn(called.Around(at.X, at.Y, CallReach)));
    }
}

return new ChickenKingRaid();
