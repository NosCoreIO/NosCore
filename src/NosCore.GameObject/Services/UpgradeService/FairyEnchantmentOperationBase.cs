//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.FairyUpgradeService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FairyOptionService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.UpgradeService;

// Rolls another rank and value for a fairy's options. The player then says which of the two sets stays.
public abstract class FairyEnchantmentOperationBase(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IFairyUpgradeService fairyUpgradeService,
        IFairyOptionService fairyOptionService, IItemCatalog itemCatalog)
    : UpgradeOperation(inventoryService, random, playerActionLog)
{
    public override UpgradePacketType Kind => UpgradePacketType.EnchantFairy;

    protected abstract MaterialType Converter { get; }

    protected override Game18NConstString SuccessMessage => Game18NConstString.ChangedFairyOptionEffects;

    protected override Game18NConstString FailureMessage => Game18NConstString.UpdateHasFailed;

    protected override bool AnnouncesResult => false;

    protected override bool ClosesWindow => false;

    protected virtual EquipmentOptionDto? KeptOption(WearableInstance fairy, UpgradePacket packet) => null;

    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet)
    {
        if (LoadSource(session, packet)?.ItemInstance is not WearableInstance fairy || !fairy.IsFairy())
        {
            return null;
        }

        if (fairy.IsBoundToAnother(session.Character.CharacterId))
        {
            return Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FairyBoundToSomeoneElseBetting));
        }

        return fairy.Upgrade == 0 || fairy.EquipmentOptions is not { Count: > 0 }
            ? Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.YouCanTryWithPlus1Fairy))
            : null;
    }

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet)
    {
        if (LoadSource(session, packet) is not { ItemInstance: WearableInstance fairy } source || !fairy.IsFairy())
        {
            return null;
        }

        var kept = KeptOption(fairy, packet);
        return new UpgradeContext(source, null, fairyUpgradeService.EnchantmentGoldCost,
            [
                MaterialCost.Of(itemCatalog, MaterialType.MysticPowerCrystal, fairyUpgradeService.EnchantmentCrystalCost),
                MaterialCost.Of(itemCatalog, Converter, 1),
            ],
            new EnchantmentData(kept?.Position));
    }

    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx) => UpgradeOutcome.Success;

    protected override void ApplySuccess(UpgradeContext ctx)
    {
        var fairy = (WearableInstance)ctx.Source.ItemInstance;
        fairy.RolledOptions = fairyOptionService.Reroll(fairy, ctx.Data<EnchantmentData>().KeptPosition).ToList();
    }

    protected override void ApplyFailure(ClientSession session, UpgradeContext ctx) { }

    protected override Task EmitOutcomeEffectsAsync(ClientSession session, UpgradeContext ctx, UpgradeOutcome outcome,
        List<IPacket> playerPackets)
    {
        playerPackets.Add(((WearableInstance)ctx.Source.ItemInstance).GenerateRolledPaSuc());
        return Task.CompletedTask;
    }

    private sealed record EnchantmentData(byte? KeptPosition);
}
