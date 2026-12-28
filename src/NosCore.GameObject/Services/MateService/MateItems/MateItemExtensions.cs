//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Networking;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

internal static class MateItemExtensions
{
    private const int EatingEffect = 5;
    private const int EatingAura = 5002;

    public static async Task ShowEatingAsync(this Mate mate, PlayerComponentBundle owner)
    {
        if (mate.Entity is { } entity)
        {
            await owner.MapInstance.SendPacketAsync(entity.GenerateEff(EatingEffect));
            await owner.MapInstance.SendPacketAsync(entity.GenerateEff(EatingAura));
        }
    }

    public static Task RefreshSheetAsync(this Mate mate, PlayerComponentBundle owner, IPartnerSkillCatalog partnerSkillCatalog) =>
        owner.SendPacketAsync(mate.GenerateSheet(owner.Inventory, partnerSkillCatalog));
}
