//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

public sealed class MateSummoningBook(IPartnerSkillCatalog partnerSkillCatalog)
    : TeacherItem(TeacherItemEffectType.MateSummoningBook, worksOn: null)
{
    public override bool Is(Item item) => base.Is(item) && item.EffectValue != MateSummoningBookRemover.Value;

    public override async Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item)
    {
        if (mate.IsSummonable)
        {
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SummoningBookAlreadyUsed));
            return false;
        }

        mate.IsSummonable = true;
        await mate.RefreshSheetAsync(owner, partnerSkillCatalog);
        await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.UsedMateSummoningBook, 8, mate.VNum));
        return true;
    }
}

public sealed class MateSummoningBookRemover(IPartnerSkillCatalog partnerSkillCatalog)
    : TeacherItem(TeacherItemEffectType.MateSummoningBook, worksOn: null)
{
    // The effect value that turns the summoning book into its remover.
    public const int Value = 1;

    public override bool Is(Item item) => base.Is(item) && item.EffectValue == Value;

    public override async Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item)
    {
        if (!mate.IsSummonable)
        {
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NosMateWithoutSummoningBookEffect));
            return false;
        }

        mate.IsSummonable = false;
        await mate.RefreshSheetAsync(owner, partnerSkillCatalog);
        await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.RemovedNosMateSummoningBookEffect, 8, mate.VNum));
        return true;
    }
}
