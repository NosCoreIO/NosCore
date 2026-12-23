//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Ecs.Extensions;

public static class ClientSessionMailExtensions
{
    // The client adds a line for every mail it gets, so a mail told twice is sent once. True when any was new.
    public static async Task<bool> GenerateMailAsync(this ClientSession session, IEnumerable<MailData> mails)
    {
        var playerName = session.Character.Name;
        var listed = session.Character.ListedMailIds;
        var unlisted = mails.Where(mail => listed.TryAdd(mail.MailDto.MailId, true)).ToList();
        foreach (var mail in unlisted)
        {
            await session.SendPacketAsync(mail.GeneratePost(mail.BoxOf(playerName)));
        }

        return unlisted.Count > 0;
    }
}
