//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Networking.ClientSession;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

// Comes after the title list, so it reads the mailbox again rather than sharing the post list's read.
public sealed class UnreadMailStep(IMailHub mailHub) : IWorldEntryStep
{
    public int Order => 2100;

    public async Task SendAsync(ClientSession session) =>
        await session.TellUnreadMailAsync(await mailHub.GetMails(-1, session.Character.CharacterId, false));
}
