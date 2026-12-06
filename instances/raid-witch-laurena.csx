// The room, the start point, the boss's spot and the clock follow a packet trace of the raid. The cheese and
// grass the trace shows around the room come in as NPCs whose use is not known yet, so they are left out, and
// the trace ends before the win, so the raid's chest is not known either.
public class WitchLaurenaRaid : InstanceScript
{
    private const short WitchLaurena = 2326;

    private readonly int _house;

    public WitchLaurenaRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(20, "raid-witch-laurena", "raid-witch-laurena")
            .ForLevels(70, 99)
            .ForTeams(20, 40)
            .Requiring(5977, 1)
            .StartingAt(48, 85)
            .WithRoom(2514, out _house, 0, 0)
            .WithReputation(2100)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.StartClock(TimeSpan.FromHours(1));
        run.SetMonsterLocker(_house, 1, WitchLaurena);
        run.Summon(_house, new MonsterSpawn(WitchLaurena, new Spot(53, 59), IsBoss: true));
    }

    public override void OnMonsterKilled(IInstanceRun run, int room, short vNum)
    {
        if (vNum == WitchLaurena)
        {
            run.Succeed();
        }
    }

    public override void OnTimeout(IInstanceRun run) => run.Fail();
}

return new WitchLaurenaRaid();
