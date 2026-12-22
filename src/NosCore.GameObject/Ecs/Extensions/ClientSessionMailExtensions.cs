//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Ecs.Extensions;

public static class ClientSessionMailExtensions
{
    public static async Task GenerateMailAsync(this ClientSession session, IEnumerable<MailData> mails)
    {
        var playerName = session.Character.Name;
        foreach (var mail in mails)
        {
            await session.SendPacketAsync(mail.GeneratePost(mail.BoxOf(playerName)));
        }
    }
}
