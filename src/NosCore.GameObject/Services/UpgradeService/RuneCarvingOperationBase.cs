//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Services.RuneService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.UpgradeService;

public abstract class RuneCarvingOperationBase(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IRuneCarvingService runeCarvingService,
        IRuneEffectService runeEffects, IItemCatalog itemCatalog)
    : UpgradeOperation(inventoryService, random, playerActionLog)
{
    private const byte ItemArgument = 2;
    private const byte MinimumWeaponLevel = 80;
    private const double SparedMaterialsChance = 0.5;

    private static readonly (MaterialType Type, RuneCarvingMaterial Used)[] Materials =
    [
        (MaterialType.LoaRunicPowder, RuneCarvingMaterial.LoaRunicPowder),
        (MaterialType.MoritiusObsidian, RuneCarvingMaterial.MoritiusObsidian),
        (MaterialType.BlackTitaniumBar, RuneCarvingMaterial.BlackTitaniumBar),
        (MaterialType.MagicDivineCrystal, RuneCarvingMaterial.MagicDivineCrystal),
        (MaterialType.BeastKingHornFragment, RuneCarvingMaterial.BeastKingHornFragment),
        (MaterialType.BelialRunestone, RuneCarvingMaterial.BelialRunestone),
        (MaterialType.PaimonShadowSliver, RuneCarvingMaterial.PaimonShadowSliver),
        (MaterialType.PaimonSoulSliver, RuneCarvingMaterial.PaimonSoulSliver),
        (MaterialType.DragonGem, RuneCarvingMaterial.DragonGem),
        (MaterialType.RunicDragonPowder, RuneCarvingMaterial.RunicDragonPowder),
        (MaterialType.Dratanium, RuneCarvingMaterial.Dratanium),
        (MaterialType.IceDragonEnergy, RuneCarvingMaterial.IceDragonEnergy),
        (MaterialType.FireDragonEnergy, RuneCarvingMaterial.FireDragonEnergy),
        (MaterialType.MoonlightDragonEnergy, RuneCarvingMaterial.MoonlightDragonEnergy),
        (MaterialType.SkyDragonEnergy, RuneCarvingMaterial.SkyDragonEnergy),
        (MaterialType.AncientDragonRunestone, RuneCarvingMaterial.AncientDragonRunestone),
        (MaterialType.CorruptedCelestialSpireFragment, RuneCarvingMaterial.CorruptedCelestialSpireFragment),
    ];

    // Null for the carving without a scroll. Every scroll keeps the gear from being damaged.
    protected virtual RuneScroll? Scroll => null;

    protected override Game18NConstString SuccessMessage => Game18NConstString.RuneUpgraded;

    protected override Game18NConstString FailureMessage => Game18NConstString.RuneUpFailMaterialsConsumed;

    protected override Game18NConstString FixedMessage => Game18NConstString.RuneUpFailWeaponDamaged;

    protected override Game18NConstString ProtectedSaveMessage => Game18NConstString.RuneUpFailWeaponNoDamaged;

    protected override bool AnnouncesResult => false;

    public override async Task<IReadOnlyList<IPacket>> ExecuteAsync(ClientSession session, UpgradePacket packet) =>
        packet.RuneAction == RuneAction.Remove ? Remove(session, packet) : await base.ExecuteAsync(session, packet);

    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet)
    {
        if (LoadGear(session, packet) is not { ItemInstance: WearableInstance gear })
        {
            return null;
        }

        if (gear.IsBoundToAnother(session.Character.CharacterId))
        {
            return Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotCarveNotYourWeapon));
        }

        if (gear.IsRuneDamaged)
        {
            return Refuse(ItemMessage(Game18NConstString.WeaponIsDamaged,
                itemCatalog.GetItemWithEffect(ItemEffectType.RuneRepairAnvil)?.VNum ?? 0));
        }

        return gear.RuneLevel() >= runeCarvingService.MaxLevel
            ? Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotCarveAnyMoreRunesAsItIsAlreadyTheHighestLevel))
            : null;
    }

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet)
    {
        if (LoadGear(session, packet) is not { ItemInstance: WearableInstance gear } source)
        {
            return null;
        }

        var level = gear.RuneLevel();
        var materials = Materials
            .Select(m => MaterialCost.Of(itemCatalog, m.Type, runeCarvingService.GetMaterialCost(KindOf(gear), level, m.Used)))
            .Where(c => c.Amount > 0)
            .ToList();
        var gold = runeCarvingService.GetGoldCost(level);
        short? scrollVNum = null;
        if (Scroll is { } scroll)
        {
            var cost = MaterialCost.Of(itemCatalog, scroll.Material, 1) with { IsScroll = true };
            materials.Add(cost);
            gold = gold * scroll.GoldPercent / 100;
            scrollVNum = session.Character.Inventory.Values.Select(i => i.ItemInstance).FirstOrDefault(cost.IsMetBy)?.ItemVNum;
        }

        return new UpgradeContext(source, null, gold, materials, scrollVNum);
    }

    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx)
    {
        var level = ((WearableInstance)ctx.Source.ItemInstance).RuneLevel();
        var success = runeCarvingService.GetSuccessRate(level) + (Scroll?.SuccessBonus ?? 0);
        var percent = roll * 100;
        if (percent < success)
        {
            return UpgradeOutcome.Success;
        }

        if (Scroll == null)
        {
            return percent < success + runeCarvingService.GetDamageRate(level) ? UpgradeOutcome.Fixed : UpgradeOutcome.Failure;
        }

        return Random.NextDouble() < SparedMaterialsChance ? UpgradeOutcome.MaterialsSpared : UpgradeOutcome.ProtectedSave;
    }

    protected override void ApplySuccess(UpgradeContext ctx)
    {
        var gear = (WearableInstance)ctx.Source.ItemInstance;
        var runes = gear.Runes ?? [];
        var carved = PickRune(gear);
        gear.Runes = runes.Where(r => r.Type != carved.Type).Select(r => r with { IsNewest = false })
            .Append(carved)
            .OrderBy(r => r.Type)
            .ToList();
        gear.IsRuneDissolved = false;
        gear.BoundCharacterId = ctx.Source.CharacterId;
    }

    protected override void ApplyFailure(ClientSession session, UpgradeContext ctx) { }

    protected override void ApplyFixed(ClientSession session, UpgradeContext ctx) =>
        ((WearableInstance)ctx.Source.ItemInstance).IsRuneDamaged = true;

    protected override Task EmitOutcomeEffectsAsync(ClientSession session, UpgradeContext ctx, UpgradeOutcome outcome,
        List<IPacket> playerPackets)
    {
        var gear = (WearableInstance)ctx.Source.ItemInstance;
        if (outcome == UpgradeOutcome.Success && runeEffects.DescribeNewest(gear) is { } newest)
        {
            playerPackets.Add(new RuSucPacket
            {
                IsUpgrade = newest.Level > 1,
                Rune = newest,
                Message = SuccessMessage,
                ItemVNum = gear.ItemVNum,
                Level = gear.RuneLevel(),
            });
            return Task.CompletedTask;
        }

        playerPackets.Add(outcome switch
        {
            UpgradeOutcome.ProtectedSave => ItemMessage(ProtectedSaveMessage, ctx.Data<short>()),
            UpgradeOutcome.MaterialsSpared => ItemMessage(Game18NConstString.RuneUpFailButProtectedMaterials, ctx.Data<short>()),
            _ => I18NPackets.Msgi(MessageType.Default, MsgMessageFor(outcome)),
        });
        return Task.CompletedTask;
    }

    protected override IEnumerable<IPacket> BuildPocketRefresh(UpgradeContext ctx, UpgradeOutcome outcome) => [RefreshSource(ctx)];

    // Which passive rune a carving gives is published nowhere: every one still open is equally likely here.
    private CarvedRune PickRune(WearableInstance gear)
    {
        var givesPower = Roll(100) < PowerRate(gear.RuneLevel());
        var open = OpenRunes(gear, givesPower);
        if (open.Count == 0)
        {
            open = OpenRunes(gear, !givesPower);
        }

        var type = open[Roll(open.Count)];
        var level = gear.Runes?.Find(r => r.Type == type)?.Level ?? 0;
        return new CarvedRune(type, (byte)(level + 1), true);
    }

    private double PowerRate(byte level) => runeCarvingService.GetPowerRate(level) is var rate and > 0
        ? rate + (Scroll?.PowerBonus ?? 0)
        : 0;

    private List<RuneType> OpenRunes(WearableInstance gear, bool power)
    {
        var carved = (gear.Runes ?? []).Where(r => runeCarvingService.IsPower(r.Type) == power).ToDictionary(r => r.Type, r => r.Level);
        var isFull = carved.Count >= (power ? runeCarvingService.MaxPowers : runeCarvingService.GetMaxPassives(KindOf(gear)));
        return runeCarvingService.GetRunes(KindOf(gear), power)
            .Where(r => carved.TryGetValue(r, out var level) ? level < runeCarvingService.MaxRuneLevel : !isFull)
            .ToList();
    }

    private IReadOnlyList<IPacket> Remove(ClientSession session, UpgradePacket packet)
    {
        if (LoadGear(session, packet) is not { ItemInstance: WearableInstance gear } source)
        {
            return [];
        }

        if (gear.IsBoundToAnother(session.Character.CharacterId))
        {
            return Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotCarveNotYourWeapon));
        }

        if (gear.RuneLevel() == 0)
        {
            return Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.WeaponHaveNoRunes));
        }

        var hammer = MaterialCost.Of(itemCatalog, MaterialType.RuneRemovalHammer, 1);
        if (session.Character.Inventory.CountItem(hammer.IsMetBy) < hammer.Amount)
        {
            return [I18NPackets.Infoi(Game18NConstString.NotEnoughIngredients)];
        }

        gear.Runes = null;
        gear.IsRuneDamaged = false;
        gear.IsRuneDissolved = false;
        return
        [
            .. InventoryService.RemoveItemAmount(session.Character, hammer.IsMetBy, hammer.Amount),
            I18NPackets.Msgi(MessageType.Default, Game18NConstString.RuneRemoved),
            new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow },
            source.GeneratePocketChange(source.Type.ToPocketType(), source.Slot),
        ];
    }

    private static MsgiPacket ItemMessage(Game18NConstString message, short itemVNum) =>
        I18NPackets.Msgi(MessageType.Default, message, ItemArgument, itemVNum);

    private static RuneGear KindOf(WearableInstance gear) =>
        gear.Item.EquipmentSlot == EquipmentType.Armor ? RuneGear.Armor : RuneGear.Weapon;

    // Main weapons from level 80 and armours with a champion level.
    private static InventoryItemInstance? LoadGear(ClientSession session, UpgradePacket packet) =>
        packet.InventoryType == PocketType.Equipment && LoadSource(session, packet) is
        {
            ItemInstance: WearableInstance
            {
                Item: { EquipmentSlot: EquipmentType.MainWeapon, LevelMinimum: >= MinimumWeaponLevel }
                or { EquipmentSlot: EquipmentType.MainWeapon or EquipmentType.Armor, IsHeroic: true }
            }
        } source
            ? source
            : null;

    protected sealed record RuneScroll(MaterialType Material, int SuccessBonus, int PowerBonus, int GoldPercent = 100);
}
