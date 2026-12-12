//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Algorithm.TattooUpgradeService;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.UpgradeService;

// The tattooist's upgrade window works on a worn tattoo. Its first mode spends gold and materials on
// one roll: success raises the tattoo a level, a major failure lowers it one, and a failure leaves it.
// Its second mode spends a Tattoo Remover to take the tattoo off. Neither is allowed while a skill
// is cooling down.
[UsedImplicitly]
public sealed class TattooUpgradeOperation(IRandomProvider random, ISkillService skillService,
        ITattooUpgradeService tattooUpgradeService, IItemCatalog itemCatalog, IClock clock)
    : IUpgradeOperation
{
    private const byte UpgradeMode = 1;
    private const byte RemovalMode = 2;

    private const byte SkillArgument = 5;

    public UpgradePacketType Kind => UpgradePacketType.UpgradeTattoo;

    public NpcDialogWindow Window => NpcDialogWindow.Upgrade;

    public NpcService? Service => NpcService.TattooUpgrade;

    public Task<IReadOnlyList<IPacket>> ExecuteAsync(ClientSession session, UpgradePacket packet)
    {
        var character = session.Character;
        if (character.InExchangeOrShop
            || !character.Skills.TryGetValue(packet.Slot, out var tattoo)
            || !tattoo.Skill.IsTattoo())
        {
            return Task.FromResult<IReadOnlyList<IPacket>>([]);
        }

        return (byte)packet.InventoryType switch
        {
            UpgradeMode => UpgradeAsync(session, tattoo),
            RemovalMode => RemoveAsync(session, tattoo),
            _ => Task.FromResult<IReadOnlyList<IPacket>>([]),
        };
    }

    private async Task<IReadOnlyList<IPacket>> UpgradeAsync(ClientSession session, CharacterSkill tattoo)
    {
        var character = session.Character;
        var level = tattoo.Level;
        if (level >= tattooUpgradeService.MaxLevel)
        {
            return Close();
        }

        if (IsCoolingDown(session))
        {
            return Refuse(Game18NConstString.CantUpTattooWhileUseSkill);
        }

        var gold = tattooUpgradeService.GetGoldCost(level);
        var materials = Enum.GetValues<TattooUpgradeMaterial>()
            .Select(m => (VNum: itemCatalog.GetMaterialVNum(ToMaterialType(m)), Amount: tattooUpgradeService.GetMaterialCost(level, m)))
            .Where(m => m.Amount > 0)
            .ToList();
        if (character.Gold < gold)
        {
            return [new InfoiPacket { Message = Game18NConstString.NotEnoughGold }, .. Close()];
        }

        if (materials.Any(m => character.InventoryService.CountItem(m.VNum) < m.Amount))
        {
            return [new InfoiPacket { Message = Game18NConstString.NotEnoughIngredients }, .. Close()];
        }

        var roll = random.Next(0, 100);
        var success = tattooUpgradeService.GetSuccessRate(level);
        var newLevel = roll < success ? (byte)(level + 1)
            : roll < success + tattooUpgradeService.GetMajorFailureRate(level) ? (byte)Math.Max(level - 1, 0)
            : level;

        await skillService.SetTattooLevelAsync(tattoo, newLevel);
        var spent = materials.SelectMany(m => character.InventoryService.RemoveItemAmountByVNum(m.VNum, m.Amount)).ToList();
        await character.SpendGoldAsync(gold);

        var message = newLevel > level
            ? new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.TattooUpgraded,
                ArgumentType = SkillArgument,
                Game18NArguments = { tattoo.SkillVNum, newLevel },
            }
            : new MsgiPacket
            {
                Type = MessageType.Default,
                Message = newLevel < level ? Game18NConstString.LevelHasBeenReducedByOne : Game18NConstString.TattooingFailed,
            };
        return [message, .. Close(), .. spent, character.GenerateSki(character.UseSp)];
    }

    private async Task<IReadOnlyList<IPacket>> RemoveAsync(ClientSession session, CharacterSkill tattoo)
    {
        var character = session.Character;
        if (IsCoolingDown(session))
        {
            return Refuse(Game18NConstString.AbleToRemoveTattooWhenCooldownOff);
        }

        var remover = itemCatalog.GetMaterialVNum(MaterialType.TattooRemover);
        if (character.InventoryService.CountItem(remover) < 1)
        {
            return [new InfoiPacket { Message = Game18NConstString.NotEnoughIngredients }, .. Close()];
        }

        await skillService.RemoveTattooAsync(character, tattoo);
        var spent = character.InventoryService.RemoveItemAmountByVNum(remover, 1);
        return
        [
            new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.TattooRemoved,
                ArgumentType = SkillArgument,
                Game18NArguments = { tattoo.SkillVNum },
            },
            .. Close(),
            .. spent,
            character.GenerateSki(character.UseSp),
        ];
    }

    private bool IsCoolingDown(ClientSession session)
    {
        var now = clock.GetCurrentInstant();
        return session.Character.PendingResets.Values.Any(readyAt => readyAt > now);
    }

    private static MaterialType ToMaterialType(TattooUpgradeMaterial material) => material switch
    {
        TattooUpgradeMaterial.LoaRunicPowder => MaterialType.LoaRunicPowder,
        TattooUpgradeMaterial.MoritiusObsidian => MaterialType.MoritiusObsidian,
        TattooUpgradeMaterial.OccultBonePowder => MaterialType.OccultBonePowder,
        TattooUpgradeMaterial.Jade => MaterialType.Jade,
        TattooUpgradeMaterial.FernonMagicCrystal => MaterialType.FernonMagicCrystal,
        TattooUpgradeMaterial.SpiritKingFragment => MaterialType.SpiritKingFragment,
        _ => throw new ArgumentOutOfRangeException(nameof(material)),
    };

    private static IPacket[] Close() => [new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow }];

    private static IPacket[] Refuse(Game18NConstString message) =>
        [new MsgiPacket { Type = MessageType.Default, Message = message }, .. Close()];
}
