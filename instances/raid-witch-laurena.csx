// Only the entrance of this raid is coded (#4204): the room, the start point, the boss's spot and the clock follow
// a packet trace that leaves before any fight. Laurena's fight, the cheese and grass around the room, the win's
// chest and every member needing a seal are not known, so none of them is here.
public class WitchLaurenaRaid : InstanceScript
{
    private const short WitchLaurena = 2326;

    private readonly int _house;

    public WitchLaurenaRaid()
    {
        Definition = InstanceDefinitionBuilder.Named(20, "raid-witch-laurena", "raid-witch-laurena")
            .WithBoss(WitchLaurena)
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
