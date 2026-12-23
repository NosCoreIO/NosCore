// Everyone for themselves in one room while meteors fall on it: whoever is near one when it bursts loses half
// or four fifths of their full HP, and a player with none left is out. A packet trace shows the players waiting
// 35 seconds in the room before the first meteors. The meteors, their rounds and the end are the raid's own
// service's.
public class DodgeMeteor : InstanceScript
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(35);

    private readonly int _room;

    public DodgeMeteor()
    {
        Definition = InstanceDefinitionBuilder.Named(0, "dodge-meteor", "dodge-meteor")
            .WithRoom(2004, out _room)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run) => run.ShowCountdown(_room, Wait);
}

return new DodgeMeteor();
