// Red against blue across one field, each side with a king to keep alive. Soldiers leave both ends every three
// seconds and walk to the other side's king; the players strike the other side's soldiers on the way. The raid
// is over when a king falls. A packet trace shows the players waiting 35 seconds on the field before the kings
// appear, and one king falling 1 min 43 s later; how long the raid lasts when neither falls is not known, so
// the five minutes here are a guess. The kings, the soldiers and their walk are the raid's own service's.
public class BushiKingDefence : InstanceScript
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(35);
    private static readonly TimeSpan Length = TimeSpan.FromMinutes(5);

    private readonly int _field;

    public BushiKingDefence()
    {
        Definition = InstanceDefinitionBuilder.Named(0, "bushi-king-defence", "bushi-king-defence")
            .WithRoom(9307, out _field)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.ShowCountdown(_field, Wait);
        run.At(Wait + Length, r => r.Succeed());
    }
}

return new BushiKingDefence();
