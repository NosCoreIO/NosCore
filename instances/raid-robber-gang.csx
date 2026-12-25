// The rooms, the start point, the monsters, the commanders, the levers and what each of them calls, the
// reinforcements, Ibrahim's room and his loot follow packet traces of three won runs, which share one layout.
public class RobberGangRaid : BossRaidScript
{
    private const short Ibrahim = 1028;
    private const short EliteSamurai = 1352;
    private const short Assassin = 1353;
    private const short Hunter = 1354;
    private const short Bomber = 1355;
    private const short Neil = 1356;
    private const short Melki = 1357;
    private const short Keru = 1358;
    private const short Garton = 1359;
    private const short Shoran = 1360;
    private const short Shay = 1361;
    private const short Rockslide = 1378;
    private const short LeverOff = 1135;
    private const short LeverOn = 1136;

    private static readonly TimeSpan ReinforcementPace = TimeSpan.FromSeconds(30);
    private static readonly Spot HideoutDoor = new(35, 43);
    private static readonly Spot PassFromHideout = new(30, 117);
    private static readonly Spot PassDoor = new(172, 30);
    private static readonly Spot BossRoomDoor = new(63, 29);

    private static readonly ItemPile[] Drops =
    [
        new(13264, 3, 1), new(2048, 1, 1), new(2035, 1, 1), new(2040, 3, 1), new(2127, 2, 1), new(2136, 1, 1), new(2036, 1, 1),
        new(1092, 1, 1), new(1021, 1, 1), new(2043, 1, 1), new(1013, 1, 1),
        .. Array.ConvertAll(
        [
            19824, 19349, 19022, 19306, 19333, 19723, 19452, 19782, 19428, 19803, 19460, 19938, 19149, 19960, 19581,
            19937, 19346, 19772, 19015, 19304, 19183, 19970, 19055, 19305, 19549, 19646, 19868, 19816, 19833, 19732
        ], gold => new ItemPile(1046, 1, gold))
    ];

    public RobberGangRaid() : base(9, "raid-robber-gang", Ibrahim)
    {
        Levels(80, 99);
        Teams(5, 15);
        Requires(1892, 1);
        Clock(TimeSpan.FromHours(1));
        Start(52, 131);
        Objective(ObjectiveKind.UseObject, LeverOff, 7);
        Reward(1877, 1);
        Reputation(2400);
        HudValue(25);
        Loot(10, Drops);

        var hideout = Room(2591, 0, 2);
        var pass = Room(2592, 0, 1);
        var bossRoom = Room(2593, 0, 0);
        var (hideoutToPass, passToHideout) = hideout.Connect(HideoutDoor, pass, PassFromHideout);
        // The way back out of Ibrahim's room never opens.
        var (passToBossRoom, _) = pass.Connect(PassDoor, bossRoom, BossRoomDoor);

        hideout.ClearedAfterTargets(2)
            .Spawn(
                Commander(Neil, new Spot(114, 104), Pack(EliteSamurai, (119, 120), (122, 115), (114, 120), (113, 120), (114, 116), (118, 112), (120, 118))),
                Commander(Melki, new Spot(74, 43), Pack(Bomber, (79, 48), (85, 45), (79, 50), (84, 44), (81, 53), (88, 45), (81, 53))))
            .Spawn(Pack(EliteSamurai, (49, 185), (52, 185), (55, 185), (107, 184), (110, 184), (114, 184), (117, 184), (136, 144), (136, 148), (141, 102), (141, 106), (147, 139), (153, 145), (154, 45), (173, 102), (173, 106), (174, 60), (178, 85)))
            .Spawn(Pack(Assassin, (68, 39), (68, 48), (80, 39), (80, 48), (106, 38), (106, 49), (107, 207), (108, 111), (108, 120), (108, 128), (111, 164), (113, 38), (113, 49), (114, 164), (116, 199), (120, 38), (120, 49), (122, 120), (122, 128), (133, 99), (133, 109)))
            .Spawn(Pack(Hunter, (49, 196), (51, 188), (53, 188), (56, 41), (56, 45), (57, 196), (87, 31), (89, 55), (108, 164), (108, 167), (110, 100), (112, 180), (113, 116), (117, 116), (117, 164), (117, 167), (118, 100), (125, 143), (125, 146), (125, 149), (141, 146), (149, 131), (155, 138), (172, 78), (175, 41), (176, 100), (176, 102), (176, 106), (176, 108), (177, 49), (179, 75)))
            .Spawn(Pack(Bomber, (53, 198), (77, 204), (77, 207), (77, 210), (102, 42), (102, 45), (115, 205), (131, 125), (139, 128), (141, 46), (143, 122), (145, 41), (149, 104), (155, 124), (164, 43), (175, 68), (176, 104)))
            .Spawn(Pack(Rockslide, (66, 43), (86, 43)));
        hideout.OnKills(2, ambush => ambush.Spawn(Pack(Assassin, (122, 111))))
            .OnKills(3, ambush => ambush.Spawn(Pack(Assassin, (47, 164), (47, 167), (58, 164), (58, 167))))
            .OnKills(6, ambush => ambush.Spawn(Pack(Assassin, (47, 169), (47, 171), (58, 169), (58, 171))))
            .OnKills(8, ambush => ambush.Spawn(Pack(Assassin, (47, 174), (58, 174))));
        Gate(hideout, hideoutToPass,
            hideout.Lever(new Spot(109, 142), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(Assassin, (110, 150), (112, 150), (113, 144), (119, 147), (122, 145), (127, 146), (129, 144), (129, 149), (137, 149), (147, 149), (152, 150), (154, 147)))),
            hideout.Lever(new Spot(60, 200), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(Bomber, (53, 203), (57, 200), (58, 200), (59, 206), (60, 208), (68, 202), (70, 203), (73, 203), (74, 204), (79, 206)))),
            hideout.Lever(new Spot(80, 56), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(Hunter, (64, 49), (68, 40), (71, 47), (75, 50), (79, 39), (79, 39), (80, 40), (82, 43), (84, 37), (84, 45)))),
            hideout.Lever(new Spot(78, 62), LeverOff, LeverOn));
        hideout.Decoy(new Spot(69, 27), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(Hunter, (45, 40), (48, 39), (48, 44), (53, 42), (53, 43))));
        hideout.Decoy(new Spot(72, 56), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(Hunter, (43, 42), (46, 41), (54, 45), (59, 40), (61, 43))));
        hideout.Decoy(new Spot(76, 56), LeverOff, LeverOn);
        hideout.Decoy(new Spot(49, 207), LeverOff, LeverOn);

        // No trace shows the share of his HP at which Keru calls for help, so he calls at the same half as the others.
        pass.ClearedAfterTargets(2)
            .Spawn(
                Commander(Keru, new Spot(87, 213), Pack(EliteSamurai, (87, 213), (87, 213), (87, 213), (87, 213), (87, 213), (96, 217), (93, 217))),
                Commander(Garton, new Spot(169, 85), Pack(Bomber, (171, 92), (179, 97), (169, 90), (173, 99), (171, 91), (176, 94), (170, 99))))
            .Spawn(Pack(EliteSamurai, (27, 150), (30, 150), (66, 172), (66, 212), (66, 213), (66, 214), (66, 215), (74, 186), (87, 186), (92, 169), (95, 166), (95, 172), (101, 186), (157, 90), (166, 207), (166, 215), (177, 149), (177, 155), (192, 96)))
            .Spawn(Pack(Assassin, (36, 177), (37, 166), (44, 166), (44, 177), (53, 166), (53, 177), (65, 188), (66, 205), (95, 168), (95, 170), (108, 188), (108, 204), (146, 62), (175, 211), (191, 61), (194, 210), (194, 212)))
            .Spawn(Pack(Hunter, (24, 143), (33, 139), (65, 212), (65, 213), (65, 214), (65, 215), (74, 193), (87, 194), (97, 166), (97, 172), (101, 194), (141, 92), (146, 99), (160, 86), (162, 76), (163, 127), (163, 133), (163, 139), (164, 74), (164, 91), (173, 91), (174, 74), (175, 77), (175, 127), (175, 133), (175, 139), (178, 86), (184, 89), (186, 96), (193, 208), (194, 162), (196, 208), (197, 161), (200, 161), (203, 160)))
            .Spawn(Pack(Bomber, (29, 170), (30, 163), (54, 170), (70, 213), (74, 202), (83, 215), (87, 202), (96, 213), (97, 168), (97, 170), (101, 202), (101, 215), (143, 66), (149, 59), (164, 115), (170, 211), (178, 67), (185, 146), (185, 158), (193, 64), (193, 214), (196, 214)))
            .Spawn(Pack(Rockslide, (74, 177), (76, 168), (85, 172), (146, 79), (163, 82), (167, 151), (169, 47), (169, 137), (170, 42), (170, 104), (175, 82), (181, 152), (191, 78)));
        pass.OnEnter(entered => entered.BringEveryoneFrom(hideout, PassFromHideout));
        Gate(pass, [passToBossRoom, passToHideout],
            pass.Lever(new Spot(23, 134), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(Assassin, (22, 145), (22, 152), (32, 142), (34, 141), (34, 145), (34, 147), (34, 151), (35, 139), (35, 143), (35, 144)))),
            pass.Lever(new Spot(87, 209), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(Hunter, (123, 209), (123, 211), (124, 212), (127, 212), (127, 214), (131, 210), (135, 212), (135, 215), (137, 212), (139, 208), (139, 213), (140, 208), (141, 208), (151, 215), (152, 210)))),
            pass.Lever(new Spot(202, 209), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(Assassin, (195, 168), (195, 179), (195, 180), (196, 172), (196, 182), (198, 195), (199, 187), (200, 194), (201, 185), (201, 186), (202, 172), (202, 184), (202, 200), (204, 188), (204, 193)))));
        pass.Decoy(new Spot(23, 137), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(Bomber, (24, 161), (25, 167), (30, 162), (31, 163), (33, 162))));
        pass.Decoy(new Spot(199, 208), LeverOff, LeverOn).OnUse(pulled => pulled.Spawn(Pack(Bomber, (171, 210), (173, 211), (174, 214), (182, 213), (193, 214), (195, 205), (196, 216))));
        pass.Decoy(new Spot(23, 131), LeverOff, LeverOn);
        // No trace pulls these three, so what they would call is not known.
        pass.Decoy(new Spot(205, 211), LeverOff, LeverOn);
        pass.Decoy(new Spot(205, 206), LeverOff, LeverOn);
        pass.Decoy(new Spot(202, 204), LeverOff, LeverOn);

        bossRoom.ClearedAfter(1, Ibrahim)
            .Spawn(Monster(Ibrahim).At(63, 59).Boss())
            .Spawn(Pack(Hunter, (62, 58), (64, 58)))
            .Spawn(Pack(Shoran, (68, 62)))
            .Spawn(Pack(Shay, (59, 62)));
        bossRoom.OnEnter(fight => fight
            .BringEveryoneFrom(pass, BossRoomDoor)
            .Every(ReinforcementPace, round => round
                .SayToRoom(Game18NConstString.EnemiesReinforcements)
                .Spawn(Pack(EliteSamurai, (47, 39), (78, 39)))
                .Spawn(Pack(Assassin, (39, 47), (88, 47)))
                .Spawn(Pack(Hunter, (35, 58), (93, 54)))
                .Spawn(Pack(Bomber, (58, 33), (67, 33)))));
    }

    // Calls the men to its side once its HP drops below half.
    private static IMonster Commander(short vNum, Spot at, IMonster[] men) =>
        Monster(vNum).At(at.X, at.Y).Target().OnHpBelow(50, hurt => hurt.Spawn(men));
}

return new RobberGangRaid();
