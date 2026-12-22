//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Data.Enumerations.Audit;

namespace NosCore.GameObject.Services.UpgradeService;

// The roll both tattoo upgrade windows share: success raises the tattoo a level, a major failure lowers
// it one unless a Tattoo Safeguard Scroll is spent on the attempt, and a failure leaves it. Nothing is
// allowed while a skill is cooling down.
public abstract class TattooUpgradeOperationBase(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog, ISkillService skillService,
        ITattooUpgradeService tattooUpgradeService, IItemCatalog itemCatalog, IClock clock)
    : IUpgradeOperation
{
    protected IInventoryService InventoryService { get; } = inventoryService;

    protected const byte SkillArgument = 5;

    protected ISkillService SkillService => skillService;

    protected IItemCatalog ItemCatalog => itemCatalog;

    public abstract UpgradePacketType Kind { get; }

    public abstract NpcDialogWindow Window { get; }

    public abstract NpcService? Service { get; }

    public abstract Task<IReadOnlyList<IPacket>> ExecuteAsync(ClientSession session, UpgradePacket packet);

    protected static CharacterSkill? FindTattoo(ClientSession session, UpgradePacket packet) =>
        session.Character.Skills.TryGetValue(packet.Slot, out var skill) && skill.Skill.IsTattoo() ? skill : null;

    protected async Task<IReadOnlyList<IPacket>> UpgradeAsync(ClientSession session, CharacterSkill tattoo, short? safeguardVNum)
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
            return [I18NPackets.Infoi(Game18NConstString.NotEnoughGold), .. Close()];
        }

        if (materials.Any(m => character.Inventory.CountItem(m.VNum) < m.Amount))
        {
            return [I18NPackets.Infoi(Game18NConstString.NotEnoughIngredients), .. Close()];
        }

        var roll = random.Next(0, 100);
        var success = tattooUpgradeService.GetSuccessRate(level);
        var majorFailure = roll >= success && roll < success + tattooUpgradeService.GetMajorFailureRate(level);
        var newLevel = roll < success ? (byte)(level + 1)
            : majorFailure && safeguardVNum is null ? (byte)Math.Max(level - 1, 0)
            : level;

        await skillService.SetTattooLevelAsync(tattoo, newLevel);
        var spent = materials.SelectMany(m => InventoryService.RemoveItemAmountByVNum(character, m.VNum, m.Amount)).ToList();
        if (safeguardVNum is { } scroll)
        {
            spent.AddRange(InventoryService.RemoveItemAmountByVNum(character, scroll, 1));
        }

        await character.SpendGoldAsync(gold);
        playerActionLog.Record(character, new PlayerAction(newLevel > level ? PlayerActionType.UpgradeSucceeded
            : majorFailure && safeguardVNum is not null ? PlayerActionType.UpgradeSaved
            : PlayerActionType.UpgradeFailed)
        {
            Gold = gold,
            UpgradeKind = Kind
        });

        var message = newLevel > level
            ? I18NPackets.Msgi(MessageType.Default, Game18NConstString.TattooUpgraded, SkillArgument, tattoo.SkillVNum, newLevel)
            : I18NPackets.Msgi(MessageType.Default, newLevel < level ? Game18NConstString.LevelHasBeenReducedByOne
                : majorFailure ? Game18NConstString.TheTattooProtectionScrollProtectedLevel
                : Game18NConstString.TattooingFailed);
        return [message, .. Close(), .. spent, character.GenerateSki(character.UseSp)];
    }

    protected bool IsCoolingDown(ClientSession session)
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

    protected static IPacket[] Close() => [new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow }];

    protected static IPacket[] Refuse(Game18NConstString message) =>
        [I18NPackets.Msgi(MessageType.Default, message), .. Close()];
}
