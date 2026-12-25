//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    // Answers the teleport question a tutorial run step opens: the yes repeats the offered map and cell.
    [UsedImplicitly]
    [OnGuri(GuriPacketType.ScriptTeleportDeclined)]
    [OnGuri(GuriPacketType.ScriptTeleport)]
    public sealed class ScriptTeleportHandler(IStoryTeleportService storyTeleports)
    {
        [UsedImplicitly]
        public Task Handle(GuriPacketReceivedEvent evt)
        {
            var player = evt.ClientSession.Character;
            switch (evt.Packet)
            {
                case { Type: GuriPacketType.ScriptTeleportDeclined }:
                    player.OfferedScriptTeleport = null;
                    return Task.CompletedTask;
                case { Type: GuriPacketType.ScriptTeleport, Argument: { } mapId, VisualId: { } x, Data: { } y }:
                    return storyTeleports.AcceptAsync(player, mapId, x, y);
                default:
                    return Task.CompletedTask;
            }
        }
    }
}
