//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

// Comes after the title list, so it reads the mailbox again rather than sharing the post list's read.
public sealed class UnreadMailStep(IMailHub mailHub) : IWorldEntryStep
{
    public int Order => 2100;

    public async Task SendAsync(ClientSession session)
    {
        var characterId = session.Character.CharacterId;
        var unread = (await mailHub.GetMails(-1, characterId, false))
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
