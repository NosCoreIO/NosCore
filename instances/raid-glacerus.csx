using System.Collections.Generic;
using System.Linq;

// The rooms, the start point, the lever, the portal and the boss's spot follow a packet trace of the raid.
// The ghosts in the den fight on the team's side; the trace shows them some seconds into the fight, so they
// come in where it first sees them.
public class GlacerusRaid : BossRaidScript
{
    private const short Glacerus = 2049;
    private const short GarrisonGhost = 2100;
    private const short BodyguardGhost = 2101;
    private const short ArcherGhost = 2102;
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

        den.Spawn(Monster(Glacerus).At(22, 13).Boss())
            .Spawn(
            [
                .. Ghosts(GarrisonGhost, new(28, 26), new(28, 26), new(35, 32), new(29, 28), new(41, 33), new(22, 26), new(30, 26), new(42, 35)),
                .. Ghosts(BodyguardGhost, new(28, 29), new(32, 25), new(20, 27), new(24, 27), new(32, 28)),
                .. Ghosts(ArcherGhost, new(28, 24), new(22, 28), new(20, 29), new(37, 30), new(40, 32), new(28, 26), new(30, 30), new(35, 32), new(34, 31), new(29, 27))
            ]);
    }

    private static IEnumerable<INpc> Ghosts(short vnum, params Spot[] cells) =>
        cells.Select(cell => Npc(vnum).At(cell.X, cell.Y).Ally());
}

return new GlacerusRaid();
