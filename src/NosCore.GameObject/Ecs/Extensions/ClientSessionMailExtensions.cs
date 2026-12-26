//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Ecs.Extensions;

public static class ClientSessionMailExtensions
{
    // The client adds a line for every mail it gets, so a mail told twice is sent once. True when any was new.
    // A player still loading in gets the whole box on entering.
    public static async Task<bool> GenerateMailAsync(this ClientSession session, IEnumerable<MailData> mails)
    {
        if (!session.IsInGame)
        {
            return false;
        }

        var listed = session.Character.ListedMailIds;
        var unlisted = mails.Where(mail => listed.TryAdd(mail.MailDto.MailId, true)).ToList();
        foreach (var mail in unlisted)
        {
            await session.SendPacketAsync(mail.GeneratePost(mail.Box));
        }

        return unlisted.Count > 0;
    }

    public static async Task TellUnreadMailAsync(this ClientSession session, IEnumerable<MailData> mails)
    {
        var characterId = session.Character.CharacterId;
        var unread = mails
            .Select(s => s.MailDto)
            .Where(mail => !mail.IsSenderCopy && mail.ReceiverId == characterId && !mail.IsOpened)
            .ToList();
        var parcels = unread.Count(mail => mail.ItemInstanceId != null);
        var notes = unread.Count - parcels;

        if (parcels > 0)
        {
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Green, Game18NConstString.NewParcelArrived, 4, parcels));
        }

        if (notes > 0)
        {
            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Green, Game18NConstString.NewNoteArrived, 4, notes));
        }
    }
}
