// The rooms, the start point, the lever, the portals, Lord Draco's spot, his sounds, the timing of his leap,
// the fireballs, the summons and the loot follow one packet trace of the raid. That trace shows two leaps,
// 25.3 seconds apart, the first 25.5 seconds after the team reached his lair, so what sets a leap off is
// assumed to be that clock alone. It shows his summons at the first leap only, when the second came with all
// of them dead, so they come back at a leap only once none is left. Where the fireballs and the summons appear
// is drawn anew over the lair each time. His skill 1225 is in his data but not in the trace, so he is kept
// from casting it.
public class DracoRaid : BossRaidScript
{
    private const short LordDraco = 2034;
    private const short TicketOfTheElementalJourney = 5511;
    private const short Fireball = 2048;
    private const short FlameGiant = 2043;
    private const short LavaSpirit = 2044;
    private const short Breath = 1223;
    private const short Leap = 1224;
    private const short NeverSeen = 1225;
    private const short AfterLanding = 1226;
    private const short LandingMark = 4431;

    private static readonly TimeSpan FirstLeap = TimeSpan.FromSeconds(25.5);
    private static readonly TimeSpan LeapEvery = TimeSpan.FromSeconds(25.3);

    public DracoRaid() : base(16, "raid-draco", LordDraco)
    {
        Levels(75, 99);
        Teams(5, 15);
        WinsPerDay(5, resetBy: TicketOfTheElementalJourney);
        Requires(5500, 1);
        Clock(TimeSpan.FromHours(1));
        Start(16, 38);
        Reward(9871, 1);
        Special(2522, 1);
        Reputation(2250);
        HudValue(25);
        Loot([new(13268, 1, 1), new(1021, 3, 1), new(1022, 2, 1), new(1009, 5, 3), new(1010, 5, 1),
            new(1012, 5, 3), new(1013, 5, 3), new(2511, 3, 1), new(2348, 3, 1)], new ItemPile(1046, 8, 20000));

        var cave = Room(214, 0, 1);
        var lair = Room(220, 0, 0);
        var (way, _) = cave.Connect(new Spot(16, 1), lair, new Spot(21, 41));
        cave.Lever(new Spot(16, 19)).OnUse(pulled => pulled.Unlock(way).Say(Game18NConstString.ADoorHasOpened));

        lair.ClearedAfter(1, LordDraco)
            .Spawn(Monster(LordDraco).At(22, 13).Boss().Holds(Leap, NeverSeen)
                .Sound(Breath, new(1719, 1720)).Sound(Leap, new(1722, 1723)).Sound(AfterLanding, new(1432)));

        lair.OnEnter(fight =>
        {
            var guards = fight.Squad(Monster(FlameGiant).Anywhere().Count(10), Monster(LavaSpirit).Anywhere().Count(10));
            fight.Every(LeapEvery, from: FirstLeap, round: leap => leap
                .Leap(LordDraco, Leap)
                .After(TimeSpan.FromSeconds(2), e => e.Spawn(Monster(Fireball).Anywhere().Count(20)))
                .After(TimeSpan.FromSeconds(4), e => e.Call(guards))
                .After(TimeSpan.FromSeconds(7), e => e.MarkLanding(LordDraco, LandingMark))
                .After(TimeSpan.FromSeconds(8.65), e => e.Land(LordDraco).Cast(LordDraco, AfterLanding)));
        });
    }
}

return new DracoRaid();
