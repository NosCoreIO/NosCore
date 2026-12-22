// The rooms, the start point, the lever, the portal and the boss's spot follow a packet trace of
// the raid. The ghosts the trace shows around Glacerus come in as NPCs, so they are left out until
// it is known whether they fight for the team or against it.
public class GlacerusRaid : RaidScript
{
    private const short Glacerus = 2049;
    private const short MysticalGlacierStone = 4504;

    private readonly int _grotto;
    private readonly int _den;

    public GlacerusRaid()
        : base(TimeSpan.FromHours(1))
    {
        Definition = InstanceDefinitionBuilder.Named(17, "raid-glacerus", "raid-glacerus")
            .WithBoss(Glacerus)
            .ForLevels(80, 99)
            .ForTeams(5, 15)
            .Requiring(5512, 1)
            .RequiringWornAmulet(MysticalGlacierStone, Game18NConstString.GlacerusAmuletNeeded)
            .StartingAt(13, 39)
            .WithRoom(2588, out _grotto, 0, 1)
            .WithRoom(2589, out _den, 0, 0)
            .WithReward(4772, 1, randomRare: true)
            .Build();
        Gates = [new LeverGate(_grotto, _den, [new Spot(13, 21)], 1000, 1045, Announced: false)];
    }

    protected override void Prepare(IInstanceRun run)
    {
        run.SpawnPortal(_grotto, new Spot(13, 7), _den, new Spot(32, 48));
        run.Summon(_den, new MonsterSpawn(Glacerus, new Spot(22, 13)));
    }
}

return new GlacerusRaid();
