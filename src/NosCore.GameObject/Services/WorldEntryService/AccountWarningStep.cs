//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.I18N;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class AccountWarningStep(IPenaltyService penaltyService, IGameLanguageLocalizer gameLanguageLocalizer) : IWorldEntryStep
{
    public int Order => 600;

    public async Task SendAsync(ClientSession session)
    {
        var warnings = await penaltyService.CountAsync(session.Account.AccountId, PenaltyType.Warning);
        if (warnings > 0)
        {
            await session.SendPacketAsync(session.Character.GenerateSay(
                gameLanguageLocalizer[LanguageKey.WARNINGS_ON_ACCOUNT, session.Account.Language, warnings],
                SayColorType.Red));
        }
    }
}
