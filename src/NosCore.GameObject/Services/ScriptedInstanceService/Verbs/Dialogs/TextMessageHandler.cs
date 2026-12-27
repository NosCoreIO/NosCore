//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using JetBrains.Annotations;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Dialogs;

[UsedImplicitly]
public sealed class TextMessageHandler : IScriptVerbHandler<TextMessageVerb>
{
    public void Handle(ScriptedInstanceRun run, TextMessageVerb verb) => run.Queue(() =>
        (verb.Room is { } room ? run.SessionsIn(room) : run.Players()).ForEachPlayerAsync((session, _) =>
            // The client holds no text for these lines, so the i18n msgi cannot carry them.
#pragma warning disable CS0618
            session.SendPacketAsync(new MsgPacket
            {
                Type = MessageType.Default,
                Message = run.GameLanguage[verb.Message, session.Account.Language, verb.Arguments]
            })));
#pragma warning restore CS0618
}
