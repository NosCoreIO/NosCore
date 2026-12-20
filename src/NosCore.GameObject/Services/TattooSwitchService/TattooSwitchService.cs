//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.TattooSwitchService;

// The new tattoo keeps the old one's level; the crystal's loa pick lands on a random skill of that loa.
public sealed class TattooSwitchService(IInventoryService inventoryService, IRandomProvider random, ISkillService skillService, List<SkillDto> skills, IClock clock)
    : ITattooSwitchService
{
    private const byte SkillArgument = 5;

    public async Task<IReadOnlyList<IPacket>> SwitchAsync(PlayerComponentBundle character, TattooChangeType type,
        short tattooVNum, short? choice)
    {
        if (character.InExchangeOrShop
            || !character.Skills.TryGetValue(tattooVNum, out var tattoo) || !tattoo.Skill.IsTattoo()
            || character.Inventory.Values.Select(i => i.ItemInstance.Item)
                .Where(i => i.Effect == ItemFor(type)).MinBy(i => i.VNum) is not { } item)
        {
            return [];
        }

        if (character.UseSp)
        {
            return [I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotUseThisItemWhileTransformed)];
        }

        var now = clock.GetCurrentInstant();
        if (character.PendingResets.Values.Any(readyAt => readyAt > now))
        {
            return [I18NPackets.Msgi(MessageType.Default, Game18NConstString.SkillNeedToBeOffToChangeTattoo)];
        }

        if (type == TattooChangeType.Loa && character.Skills.Values
                .Any(s => s.SkillVNum != tattooVNum && s.Skill.IsTattoo() && s.Skill.CastId == choice))
        {
            return [I18NPackets.Msgi(MessageType.Default, Game18NConstString.AlreadyHaveTatooType)];
        }

        var candidates = skills.Where(s => s.IsTattoo() && s.SkillVNum != tattooVNum && type switch
        {
            TattooChangeType.Loa => s.CastId == choice,
            TattooChangeType.Skill => s.CastId == tattoo.Skill.CastId && s.SkillVNum == choice,
            _ => s.CastId == tattoo.Skill.CastId,
        }).ToList();
        if (candidates.Count == 0)
        {
            return [];
        }

        var replacement = candidates[random.Next(0, candidates.Count)];
        var level = tattoo.Level;
        await skillService.RemoveTattooAsync(character, tattoo);
        await skillService.LearnTattooAsync(character, replacement);
        await skillService.SetTattooLevelAsync(character.Skills[replacement.SkillVNum], level);
        var spent = inventoryService.RemoveItemAmountByVNum(character, item.VNum, 1);
        return
        [
            I18NPackets.Msgi(MessageType.Default, Game18NConstString.SwitchedToTattoo, SkillArgument, replacement.SkillVNum),
            .. spent,
            character.GenerateSki(character.UseSp),
        ];
    }

    private static ItemEffectType ItemFor(TattooChangeType type) => type switch
    {
        TattooChangeType.Loa => ItemEffectType.LoaSwitchCrystal,
        TattooChangeType.Skill => ItemEffectType.TattooSwitchScroll,
        _ => ItemEffectType.RandomTattooSwitchScroll,
    };
}
