public class TimeSpace63 : TimeSpaceScript
{
    public TimeSpace63() : base(63, LanguageKey.TIMESPACE_63_TITLE)
    {
        Levels(65, 99);
        Start(6, 9);
        Requires(1012, 6);
        Lives(2);
        Clock(TimeSpan.FromSeconds(540));
        Objective(ObjectiveKind.KillMonster, 266, 1);
        Special(225, 1);
        Reward(2003, 4);
        Reward(1087, 1);
        Reputation(975);

        var room1 = Room(4713, 2, 10);
        var room2 = Room(4708, 2, 9);
        var throne = Room(34, 2, 8);

        room1.Portal(new(8, 0), room2, new(8, 17), locked: false);

        room2.Portal(new(8, 0), throne, new(14, 58), locked: false);
        room2.Portal(new(8, 17), room1, new(8, 0), locked: false);

        throne.Portal(new(14, 58), room2, new(8, 0), locked: false);

        room1.OnEnter(r => r.Say(Game18NConstString.MissionStartWhenEnterFirstRoom));

        throne.Spawn(Npc(335).At(19, 34).Ally(), Npc(323).At(17, 34).Ally())
            .Spawn(Item(1042).At(29, 17), Item(1042).At(27, 17), Item(1042).At(25, 17))
            .OnEnter(r => r.Dialog(6312))
            .OnDialogClosed(6312, r => r
                .Spawn(
                    Monster(950).At(28, 26), Monster(243).At(28, 24), Monster(243).At(20, 27), Monster(950).At(15, 26),
                    Monster(243).At(15, 24), Monster(243).At(14, 28), Monster(254).At(13, 24),
                    Monster(266).At(21, 22).Bonus().OnDeath(e => e
                        .Dismiss(950)
                        .Say(Game18NConstString.QuickMissionComplete)
                        .Dialog(6313)
                        .Succeed()))
                .Say(Game18NConstString.NewGoal))
            .OnKills(1, r => r.Spawn(Monster(265).At(13, 30)))
            .OnKills(2, r => r.Spawn(Monster(265).At(16, 30)))
            .OnKills(3, r => r.Spawn(Monster(265).At(22, 30)))
            .OnKills(4, r => r.Spawn(Monster(265).At(20, 30)))
            .OnKills(5, r => r.Spawn(
                Monster(254).At(16, 27), Monster(262).At(18, 22), Monster(254).At(22, 29), Monster(254).At(27, 27),
                Monster(254).At(30, 21)))
            .OnKills(6, r => r.Spawn(Monster(263).At(16, 25)))
            .OnKills(7, r => r.Spawn(Monster(263).At(21, 25)))
            .OnKills(8, r => r.Spawn(Monster(263).At(26, 25)))
            .OnKills(10, r => r.Spawn(Monster(262).At(25, 22)));
    }
}

return new TimeSpace63();
