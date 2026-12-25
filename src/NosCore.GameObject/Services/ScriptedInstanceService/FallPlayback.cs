//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;

namespace NosCore.GameObject.Services.ScriptedInstanceService;

// Players a run brings back the moment they fall. The client drops a revive that arrives while the fall still
// plays and then takes the player for dead: they cannot walk, fight or be clicked. So it is shown a little later.
public sealed class FallPlayback(IClock clock)
{
    public static readonly TimeSpan Length = TimeSpan.FromSeconds(2);

    // A player can leave outside the run's queue.
    private readonly ConcurrentDictionary<long, Instant> _endsAt = new();

    public void Start(PlayerComponentBundle player) =>
        _endsAt[player.CharacterId] = clock.GetCurrentInstant().Plus(Duration.FromTimeSpan(Length));

    // True when the player's fall was still playing. Whoever leaves the run then has to be shown standing up elsewhere.
    public bool Interrupt(long characterId) => _endsAt.TryRemove(characterId, out _);

    public async Task TakeHomeAsync(ClientSession session, Func<Task> goHome)
    {
        var stillFalling = Interrupt(session.Character.CharacterId);
        await goHome();
        if (stillFalling)
        {
            await session.Character.SendPacketAsync(session.Character.GenerateRevive());
        }
    }

    public async Task ShowStandingUpAsync(ScriptedInstanceRun run)
    {
        var now = clock.GetCurrentInstant();
        foreach (var session in run.Players().Where(s => s.HasPlayerEntity).ToList())
        {
            var player = session.Character;
            if (_endsAt.TryGetValue(player.CharacterId, out var endsAt) && now >= endsAt && Interrupt(player.CharacterId))
            {
                await run.BroadcastAsync(player.GenerateRevive());
            }
        }
    }
}
