//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using NosCore.Algorithm.PartnerGearExchangeService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ClientPackets.Inventory;

namespace NosCore.GameObject.Services.UpgradeService;

// Turns a player's weapon or armour into the partner's piece of the same attack type, which keeps its level, rarity,
// upgrade and values.
[UsedImplicitly]
public sealed class PartnerGearOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        IItemCatalog itemCatalog, IPartnerGearExchangeService exchangeService)
    : UpgradeOperation(inventoryService, random, playerActionLog)
{
    private const short ShownPocketSlot = 27;

    public override UpgradePacketType Kind => UpgradePacketType.ItemToPart;

    public override NpcService? Service => NpcService.PartnerEquipment;

    protected override bool AnnouncesResult => false;

    protected override Game18NConstString SuccessMessage => default;

    protected override Game18NConstString FailureMessage => default;

    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet)
    {
        if (LoadGear(session, packet)?.ItemInstance is not WearableInstance gear)
        {
            return null;
        }

        Game18NConstString? refusal = gear.EquipmentOptions is { Count: > 0 } ? Game18NConstString.NoOptionsOnPartnerItems
            : gear.Runes is { Count: > 0 } ? Game18NConstString.YouCantTradeRuneWeaponsForPartnerEquipment
            : null;
        return refusal is { } message ? Refuse(I18NPackets.Msgi(MessageType.Default, message)) : null;
    }

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet)
    {
        if (LoadGear(session, packet) is not { ItemInstance: { Item: var item } } source
            || itemCatalog.GetPartnerGear(item) is not { } partnerItem)
        {
            return null;
        }

        return new UpgradeContext(
            Source: source,
            Target: null,
            GoldCost: exchangeService.GetGoldCost(item.LevelMinimum),
            MaterialCosts: [MaterialCost.Of(itemCatalog, MaterialType.RiverSand, exchangeService.GetSandCost(item.LevelMinimum))],
            ExtraData: partnerItem);
    }

    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx) => UpgradeOutcome.Success;

    protected override void ApplySuccess(UpgradeContext ctx)
    {
        var gear = (WearableInstance)ctx.Source.ItemInstance;
        var partnerItem = ctx.Data<Item>();
        gear.MadeFrom = gear.Item;
        gear.HoldingVNum = gear.ItemVNum;
        gear.Item = partnerItem;
        gear.ItemVNum = partnerItem.VNum;
    }

    protected override void ApplyFailure(ClientSession session, UpgradeContext ctx) { }

    protected override IEnumerable<IPacket> BuildPocketRefresh(UpgradeContext ctx, UpgradeOutcome outcome)
    {
        yield return RefreshSource(ctx);
        yield return new PdtiPacket
        {
            Type = PdtiPacketType.ConvertIntoPartnerEquipment,
            Vnum = ctx.Source.ItemInstance.ItemVNum,
            RecipeAmount = 1,
            Slot = ShownPocketSlot,
            ItemUpgrade = ctx.Source.ItemInstance.Upgrade,
            Rare = ctx.Source.ItemInstance.Rare,
        };
    }

    private static InventoryItemInstance? LoadGear(ClientSession session, UpgradePacket packet) =>
        packet.InventoryType == PocketType.Equipment && LoadSource(session, packet) is { ItemInstance: WearableInstance gear } source
        && IsWeaponOrArmor(gear) && !gear.Item.IsPartnerGear()
            ? source
            : null;
}
