//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Linq;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.MateService;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

[UsedImplicitly]
public sealed class TeleportHandler : IScriptVerbHandler<TeleportVerb>
{
    public void Handle(ScriptedInstanceRun run, TeleportVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, async () =>
        {
            var inside = run.PlayersOf(room)
                .Where(p => Math.Max(Math.Abs(p.PositionX - verb.From.X), Math.Abs(p.PositionY - verb.From.Y)) <= verb.Radius).ToList();
            await inside.ForEachPlayerAsync(async player =>
            {
                await player.TeleportAsync(verb.To.X, verb.To.Y);
                var mates = player.Mates.Values.Where(m => m.IsTeamMember && m.Entity is { } entity && entity.MapInstance == room);
                foreach (var (mate, mateX, mateY) in MatePlacement.Arrange(verb.To.X, verb.To.Y, room.Map, mates.ToList()))
                {
                    if (mate.Entity is { } entity)
                    {
                        await entity.TeleportAsync(mateX, mateY);
                    }
                }
            });
        });
    }
}
