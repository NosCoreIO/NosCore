//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

public sealed class PartnerSkin(IPartnerSkillCatalog partnerSkillCatalog, IGameEventDispatcher gameEvents) : IMateItem
{
    // A pet is told that the costume does not fit, like the wrong partner.
    public MateType? WorksOn => null;

    public bool Is(Item item) => item.ItemType == ItemType.Special && item.Effect == ItemEffectType.ApplySkinPartner;

    public async Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item)
    {
        if (mate.MateType != MateType.Partner || mate.VNum != item.EffectValue || item.Morph == 0)
        {
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CostumeNotFit));
            return false;
        }

        if (mate.Skin != 0)
        {
            return false;
        }

        mate.Skin = item.Morph;
        if (mate.Entity is { } entity)
        {
            entity.Morph = mate.Morph;
            await owner.MapInstance.SendPacketAsync(entity.GenerateCMode());
            await mate.RefreshMovementAsync(gameEvents);
        }

        await mate.RefreshSheetAsync(owner, partnerSkillCatalog);
        return true;
    }
}
