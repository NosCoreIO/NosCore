// The rooms, the start point, the lever, the portal and the boss's spot follow a packet trace of
// the raid. The ghosts the trace shows around Glacerus come in as NPCs, so they are left out until
// it is known whether they fight for the team or against it.
public class GlacerusRaid : BossRaidScript
{
    private const short Glacerus = 2049;
    private const short MysticalGlacierStone = 4504;
    private const short TicketOfTheElementalJourney = 5511;

    public GlacerusRaid() : base(17, "raid-glacerus", Glacerus)
    {
        Levels(80, 99);
        Teams(5, 15);
        WinsPerDay(5, Game18NConstString.GlacerusIceCold, resetBy: TicketOfTheElementalJourney);
        Requires(5512, 1);
        RequiresWornAmulet(MysticalGlacierStone, Game18NConstString.GlacerusAmuletNeeded);
        Clock(TimeSpan.FromHours(1));
        Start(13, 39);
        Reward(4772, 1, randomRare: true);
        Special(2523, 1);
        Reputation(2400);

        var grotto = Room(2588, 0, 1);
        var den = BossRoom(2589, 0, 0);
        var way = grotto.Portal(new Spot(13, 7), den, new Spot(32, 48));
        grotto.Lever(new Spot(13, 21)).OnUse(pulled => pulled.Unlock(way));

        den.Spawn(Monster(Glacerus).At(22, 13).Boss());
    }
}

return new GlacerusRaid();
