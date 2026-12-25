public class TimeSpace14 : TimeSpaceScript
{
    public TimeSpace14() : base(14, LanguageKey.TIMESPACE_14_TITLE)
    {
        Levels(24, 99);
        Start(11, 11);
        Requires(1012, 2);
        Lives(3);
        ProtectNpc();
        Clock(TimeSpan.FromSeconds(300));
        Draw(717, 1);
        Draw(709, 1);
        Special(1013, 10);
        Reward(2028, 5);
        Reward(1087, 1);
        Reputation(240);

        var room1 = Room(4100, 0, 7);
        var room2 = Room(4100, 1, 7);
        var room3 = Room(2103, 2, 7);
        var room4 = Room(4102, 3, 7);
        var room5 = Room(4103, 3, 8);
        var room6 = Room(4102, 3, 9);
        var room7 = Room(4105, 3, 10);
        var room8 = Room(4107, 4, 10);
        var room9 = Room(4111, 4, 9);
        var room10 = Room(4112, 5, 9);
        var room11 = Room(4102, 2, 10);
        var room12 = Room(4108, 3, 11);

        room1.Connect(new(28, 15), room2, new(1, 15), locked: false);
        room2.Connect(new(28, 15), room3, new(8, 26), locked: false, backLocked: true);
        var (room3ToRoom4, _) = room3.Connect(new(41, 26), room4, new(1, 14), backLocked: false);
        room4.Connect(new(14, 28), room5, new(14, 1), locked: false);
        room5.Connect(new(14, 28), room6, new(14, 1), locked: false, backLocked: true);
        var (room6ToRoom7, _) = room6.Connect(new(14, 28), room7, new(14, 1), backLocked: false);
        var (room7ToRoom8, _) = room7.Connect(new(28, 15), room8, new(1, 14));
        var (_, room12ToRoom7) = room7.Connect(new(14, 28), room12, new(14, 5), locked: false, backLocked: true);
        var (_, room11ToRoom7) = room7.Connect(new(1, 14), room11, new(28, 14), locked: false, backLocked: true);
        var (room8ToRoom9, _) = room8.Connect(new(14, 1), room9, new(14, 28));
        var (room9ToRoom10, _) = room9.Connect(new(28, 15), room10, new(1, 15), backLocked: false);
        room10.Exit(new(14, 1), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        room2.OnEnter(r => r.Dialog(6075));

        room3.Spawn(
            Monster(107).At(39, 31),
            Monster(19).At(39, 15),
            Monster(107).At(37, 29),
            Monster(107).At(37, 25),
            Monster(107).At(36, 21),
            Monster(19).At(37, 12),
            Monster(107).At(34, 37),
            Monster(107).At(33, 26),
            Monster(107).At(35, 22),
            Monster(107).At(34, 20),
            Monster(107).At(32, 38),
            Monster(107).At(32, 34),
            Monster(111).At(32, 26));
        room3.Spawn(
            Npc(321).At(16, 29).Ally(),
            Npc(321).At(16, 17).Ally(),
            Npc(321).At(14, 17).Ally(),
            Npc(321).At(14, 11).Ally(),
            Npc(321).At(18, 10).Ally(),
            Npc(321).At(14, 25).Ally(),
            Npc(321).At(14, 21).Ally(),
            Npc(321).At(14, 17).Ally(),
            Npc(321).At(14, 14).Ally(),
            Npc(321).At(12, 30).Ally(),
            Npc(321).At(12, 29).Ally(),
            Npc(321).At(14, 23).Ally(),
            Npc(321).At(12, 14).Ally(),
            Npc(321).At(14, 11).Ally(),
            Npc(321).At(14, 13).Ally());
        room3.Lever(new(37, 10)).OnUse(r => r
            .Unlock(room3ToRoom4)
            .Objective(LanguageKey.TIMESPACE_GOAL_FIND_LEVER_AND_FLEE));
        // The mine is attacked every 30 seconds while someone is in it, nine times.
        room3.OnEnter(r => r
                .Objective(LanguageKey.TIMESPACE_GOAL_FIND_LEVER_AND_FLEE)
                .StartRoomClock(TimeSpan.FromSeconds(600)));
        IMonster[] firstAttack =
        [
            Monster(105).At(30, 27), Monster(105).At(32, 19), Monster(108).At(32, 24), Monster(108).At(32, 33)
        ];
        IMonster[][] attacks =
        [
            firstAttack,
            firstAttack,
            [
                Monster(105).At(30, 27), Monster(105).At(30, 32), Monster(105).At(32, 19),
                Monster(108).At(32, 24), Monster(108).At(32, 33), Monster(109).At(33, 34)
            ],
            [
                Monster(105).At(30, 27), Monster(105).At(30, 32), Monster(105).At(32, 19),
                Monster(108).At(32, 33), Monster(109).At(33, 34)
            ],
            [
                Monster(105).At(30, 27), Monster(105).At(30, 32), Monster(105).At(30, 38), Monster(105).At(32, 19),
                Monster(108).At(32, 33), Monster(109).At(33, 29), Monster(109).At(33, 34)
            ],
            [Monster(105).At(30, 32), Monster(105).At(32, 19), Monster(108).At(32, 33), Monster(109).At(33, 29)],
            [
                Monster(105).At(30, 32), Monster(105).At(32, 19), Monster(106).At(30, 35),
                Monster(108).At(32, 33), Monster(109).At(33, 29)
            ],
            [Monster(106).At(30, 35)],
            [Monster(106).At(30, 35)]
        ];
        for (var round = 0; round < attacks.Length; round++)
        {
            var attack = attacks[round];
            room3.Every(TimeSpan.FromSeconds(30), r => r
                .Say(Game18NConstString.EnemiesReinforcements)
                .Spawn(attack), from: TimeSpan.FromSeconds(30 * round), times: 1);
        }

        room4.Spawn(Npc(332).At(15, 15).Protected().Escort());
        room4.OnEnter(r => r.Dialog(6076));

        room5.Spawn(
            Monster(56).At(19, 15),
            Monster(56).At(12, 19),
            Monster(56).At(10, 10));

        room6.Spawn(Monster(20).At(14, 15), Monster(136).At(12, 13));
        room6.OnKills(1, r => r.Spawn(Monster(136).At(16, 13)))
            .OnKills(2, r => r.Spawn(Monster(136).At(20, 14), Monster(58).At(24, 13)))
            .OnKills(4, r => r.Spawn(Monster(58).At(20, 16)));
        room6.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_KILL_THEM))
            .OnCleared(r => r
                .Unlock(room6ToRoom7)
                .Say(Game18NConstString.QuickMissionComplete)
                .Unlock(room7ToRoom8));

        room8.Spawn(
            Monster(136).At(14, 20),
            Monster(136).At(10, 16),
            Monster(58).At(7, 12));
        room8.OnKills(1, r => r.Spawn(Monster(58).At(17, 15), Monster(58).At(21, 13)));
        room8.LeverOnOneOf([new(16, 12), new(19, 15), new(22, 23), new(18, 13), new(20, 21)]).OnUse(r => r
            .Unlock(room8ToRoom9)
            .AddTime(TimeSpan.FromSeconds(100))
            .Say(LanguageKey.TIMESPACE_LEVER_OVER_THERE));
        room8.OnEnter(r => r.Say(LanguageKey.TIMESPACE_LEVER_OVER_THERE));

        room9.Spawn(Monster(56).At(10, 17), Monster(56).At(13, 12));
        room9.OnKills(1, r => r.Spawn(Monster(56).At(14, 22)))
            .OnKills(2, r => r.Spawn(Monster(56).At(14, 6)))
            .OnKills(3, r => r.Spawn(Monster(136).At(10, 14), Monster(136).At(13, 18)))
            .OnKills(4, r => r.Spawn(Monster(136).At(13, 10)));
        room9.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_KILL_THEM))
            .OnCleared(r => r
                .Unlock(room9ToRoom10)
                .Say(Game18NConstString.QuickMissionComplete));

        room10.OnEnter(r => r.Dialog(6077).Say(LanguageKey.TIMESPACE_EXIT_IN_SIGHT));

        room11.Spawn(Monster(58).At(16, 17), Monster(58).At(14, 10));
        room11.OnKills(1, r => r.Spawn(Monster(66).At(10, 14), Monster(66).At(19, 16)))
            .OnKills(3, r => r.Spawn(Monster(140).At(7, 16)))
            .OnKills(5, r => r.Spawn(Monster(140).At(10, 10)));
        room11.Lever(new(16, 24)).OnUse(r => r
            .Unlock(room11ToRoom7)
            .AddTime(TimeSpan.FromSeconds(150))
            .Say(LanguageKey.TIMESPACE_PULL_LEVER_OPEN_PORTAL));
        room11.OnEnter(r => r.Say(LanguageKey.TIMESPACE_PULL_LEVER_OPEN_PORTAL));

        room12.Spawn(
            Monster(102).At(21, 13),
            Monster(102).At(16, 13),
            Monster(102).At(13, 16));
        room12.OnKills(2, r => r.Spawn(Monster(136).At(23, 17)))
            .OnKills(3, r => r.Spawn(Monster(136).At(11, 11), Monster(136).At(15, 23)));
        room12.OnEnter(r => r.Objective(LanguageKey.TIMESPACE_GOAL_ENEMIES_KILL_THEM))
            .OnCleared(r => r
                .Unlock(room12ToRoom7)
                .Say(Game18NConstString.QuickMissionComplete));
    }
}

return new TimeSpace14();
