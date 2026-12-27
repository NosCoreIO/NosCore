//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Shared.I18N;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class InventoryStep(ILogger<InventoryStep> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
    IMinilandService minilandProvider) : IWorldEntryStep
{
    public int Order => 1350;

    public async Task SendAsync(ClientSession session)
    {
#pragma warning disable CS0618
        await session.SendPacketsAsync(session.Character.GenerateInv(logger, logLanguage));
#pragma warning restore CS0618
        await session.SendPacketAsync(session.Character.GenerateMlobjlst(
            minilandProvider.GetInstalledObjects(session.Character.CharacterId)));
    }
}
