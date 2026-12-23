// Everyone for themselves on the farm: a sheep caught is worth points, and so is another player. The
// catching opens after the wait and the ranking closes it five minutes later. A few sheep stray in during
// the wait, then a flock every five seconds; a packet trace shows flocks of three to five, so four here.
// Farms of up to ten players were sent about 260 sheep and farms of eleven about 500: a flock for every ten.
// Every sheep of the trace faces south and is simply there, with no summoning effect.
public class SheepFarm : InstanceScript
{
    private const short Sheep = 9;
    private const int FlockSize = 4;
    private const int PlayersAFlock = 10;
    private const byte SheepFacing = 2;

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(40);
    private static readonly TimeSpan Length = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan StrayEvery = TimeSpan.FromSeconds(7);
    private static readonly int[] Strays = [2, 3, 1, 1, 1];
    private static readonly TimeSpan FirstFlock = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan FlockEvery = TimeSpan.FromSeconds(5);

    private readonly int _farm;

    public SheepFarm()
    {
        Definition = InstanceDefinitionBuilder.Named(0, "sheep-farm", "sheep-farm")
            .WithRoom(2009, out _farm)
            .Build();
    }

    public override void OnFirstEnter(IInstanceRun run)
    {
        run.ShowCountdown(_farm, Wait);
        for (var i = 0; i < Strays.Length; i++)
        {
            var count = Strays[i];
            run.At(StrayEvery * (i + 1), r => Release(r, count));
        }

        for (var at = Wait + FirstFlock; at < Wait + Length; at += FlockEvery)
        {
            run.At(at, r => Release(r, FlockSize * Flocks(r)));
        }

        run.At(Wait + Length, r => r.Succeed());
    }

    private int Flocks(IInstanceRun run) => Math.Max(1, (run.PlayersIn(_farm) + PlayersAFlock - 1) / PlayersAFlock);

    private void Release(IInstanceRun run, int count)
    {
        for (var i = 0; i < count; i++)
        {
            run.Summon(_farm, new MonsterSpawn(Sheep, run.RandomCell(_farm), IsHostile: false,
                Direction: SheepFacing, Effect: SpawnEffectType.NoEffect));
        }
    }
}

return new SheepFarm();
