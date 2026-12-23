// Only the entrance of this raid is coded (#4204): the room, the start point, the boss's spot and the clock follow
// a packet trace that leaves before any fight. Laurena's fight, the cheese and grass around the room, the win's
// chest and every member needing a seal are not known, so none of them is here.
public class WitchLaurenaRaid : BossRaidScript
{
    private const short WitchLaurena = 2326;

    public WitchLaurenaRaid() : base(20, "raid-witch-laurena", WitchLaurena)
    {
        Levels(70, 99);
        Teams(20, 40);
        Requires(5977, 1);
        Clock(TimeSpan.FromHours(1));
        Start(48, 85);
        Reputation(2100);

        Room(2514, 0, 0).ClearedAfter(1, WitchLaurena)
            .Spawn(Monster(WitchLaurena).At(53, 59).Boss());
    }
}

return new WitchLaurenaRaid();
