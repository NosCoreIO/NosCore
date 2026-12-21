//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Dialogs;

[UsedImplicitly]
public sealed class ClientMessageHandler : IScriptVerbHandler<ClientMessageVerb>
{
    public void Handle(ScriptedInstanceRun run, ClientMessageVerb verb)
    {
        var packet = verb.Value is { } value
            ? I18NPackets.Msgi(MessageType.Default, verb.Message, 4, value)
            : I18NPackets.Msgi(MessageType.Default, verb.Message);
        if (verb.Room is not { } roomId)
        {
            run.Queue(() => run.BroadcastAsync(packet));
            return;
        }

        var room = run.Room(roomId);
        run.OnRoomLater(room, () => room.SendPacketAsync(packet));
    }
}
