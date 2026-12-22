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
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.UpgradeService;

public abstract class FairyUpgradeOperationBase(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IFairyUpgradeService fairyUpgradeService,
        IFairyOptionService fairyOptionService, IShellOptionService shellOptionService, IItemCatalog itemCatalog)
    : UpgradeOperation(inventoryService, random, playerActionLog)
{
    private const byte ItemArgument = 2;

    public override UpgradePacketType Kind => UpgradePacketType.UpgradeFairy;

    protected abstract bool IsProtected { get; }

    protected override Game18NConstString SuccessMessage => Game18NConstString.PercentageHasLeveledUp;

    protected override Game18NConstString FailureMessage => Game18NConstString.UpdateHasFailed;

    protected override Game18NConstString FixedMessage => Game18NConstString.UpgradeFailedAndFairyOvercharged;

    protected override Game18NConstString ProtectedSaveMessage => Game18NConstString.UpgradeFailedButNotOvercharged;

    protected override bool AnnouncesResult => false;

    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet)
    {
        if (LoadFairy(session, packet) is not { ItemInstance: WearableInstance fairy })
        {
            return null;
        }

        if (fairy.IsBoundToAnother(session.Character.CharacterId))
        {
            return Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FairyBoundToSomeoneElseLevelling));
        }

        if (fairy.Upgrade >= fairyUpgradeService.MaxLevel)
        {
            return Refuse(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ThisFairyAlreadyMax));
        }

        return fairy.IsOvercharged
            ? Refuse(ItemMessage(Game18NConstString.FairyOverchargedUseItem, ItemEffectType.FairyOverchargeRemoval))
            : null;
    }

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet)
    {
        if (LoadFairy(session, packet) is not { } source)
        {
            return null;
        }

        var level = source.ItemInstance.Upgrade;
        var materials = new[]
            {
                (Type: MaterialType.MysticPowerCrystal, Used: FairyUpgradeMaterial.MysticPowerCrystal),
                (Type: MaterialType.TimeSpaceShard, Used: FairyUpgradeMaterial.TimeSpaceShard),
                (Type: MaterialType.PowerfulTimeSpaceShard, Used: FairyUpgradeMaterial.PowerfulTimeSpaceShard),
            }
            .Select(m => MaterialCost.Of(itemCatalog, m.Type, fairyUpgradeService.GetUpgradeMaterialCost(level, m.Used)))
            .Where(c => c.Amount > 0)
            .ToList();
        if (IsProtected)
        {
            materials.Add(MaterialCost.Of(itemCatalog, MaterialType.FairyProtectionScroll, 1));
        }

        return new UpgradeContext(source, null, fairyUpgradeService.UpgradeGoldCost, materials);
    }

    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx)
    {
        var level = ctx.Source.ItemInstance.Upgrade;
        var success = fairyUpgradeService.GetSuccessRate(level);
        var percent = roll * 100;
        return percent < success ? UpgradeOutcome.Success
            : percent >= success + fairyUpgradeService.GetOverchargeRate(level) ? UpgradeOutcome.Failure
            : IsProtected ? UpgradeOutcome.ProtectedSave
            : UpgradeOutcome.Fixed;
    }

    protected override Task StoreOutcomeAsync(UpgradeContext ctx, UpgradeOutcome outcome) =>
        outcome == UpgradeOutcome.Success && ctx.Source.ItemInstance is WearableInstance fairy
            ? shellOptionService.ReplaceAsync(fairy, fairyOptionService.RollNext(fairy))
            : Task.CompletedTask;

    protected override void ApplySuccess(UpgradeContext ctx)
    {
        var fairy = (WearableInstance)ctx.Source.ItemInstance;
        fairy.Upgrade++;
        fairy.IsRestored = false;
        fairy.BoundCharacterId = ctx.Source.CharacterId;
    }

    protected override void ApplyFailure(ClientSession session, UpgradeContext ctx) { }

    protected override void ApplyFixed(ClientSession session, UpgradeContext ctx) =>
        ((WearableInstance)ctx.Source.ItemInstance).IsOvercharged = true;

    protected override Task EmitOutcomeEffectsAsync(ClientSession session, UpgradeContext ctx, UpgradeOutcome outcome,
        List<IPacket> playerPackets)
    {
        var fairy = (WearableInstance)ctx.Source.ItemInstance;
        playerPackets.Add(outcome switch
        {
            UpgradeOutcome.Success => fairy.GeneratePaCompl(fairy.OptionsNewestFirst()[0], SuccessMessage),
            UpgradeOutcome.ProtectedSave => ItemMessage(ProtectedSaveMessage, ItemEffectType.FairyProtectionScroll),
            _ => I18NPackets.Msgi(MessageType.Default, MsgMessageFor(outcome)),
        });
        return Task.CompletedTask;
    }

    protected override IEnumerable<IPacket> BuildPocketRefresh(UpgradeContext ctx, UpgradeOutcome outcome) => [RefreshSource(ctx)];

    private MsgiPacket ItemMessage(Game18NConstString message, ItemEffectType item) =>
        I18NPackets.Msgi(MessageType.Default, message, ItemArgument, itemCatalog.GetItemWithEffect(item)?.VNum ?? 0);

    private static InventoryItemInstance? LoadFairy(ClientSession session, UpgradePacket packet) =>
        LoadSource(session, packet) is { } source && source.ItemInstance.IsFairy() ? source : null;
}
