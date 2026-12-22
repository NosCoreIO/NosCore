//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.ShellUpgradeService;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.GameObject.Services.ShellUpgradeOptionService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.UpgradeService;

public abstract class ShellUpgradeOperationBase(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IShellUpgradeService shellUpgradeService,
        IShellUpgradeOptionService shellUpgradeOptions, IItemCatalog itemCatalog)
    : UpgradeOperation(inventoryService, random, playerActionLog)
{
    private const byte ItemArgument = 2;

    private static readonly (MaterialType Type, ShellUpgradeMaterial Used)[] Materials =
    [
        (MaterialType.SimpleShellPowder, ShellUpgradeMaterial.SimpleShellPowder),
        (MaterialType.ShellPowder, ShellUpgradeMaterial.ShellPowder),
        (MaterialType.ImprovedShellPowder, ShellUpgradeMaterial.ImprovedShellPowder),
        (MaterialType.LegendaryShellPowder, ShellUpgradeMaterial.LegendaryShellPowder),
        (MaterialType.ShellStabiliser, ShellUpgradeMaterial.ShellStabiliser),
    ];

    public override UpgradePacketType Kind => UpgradePacketType.UpgradeShell;

    // Null for the upgrade without a scroll. Every scroll keeps the level from dropping.
    protected virtual ShellScroll? Scroll => null;

    protected override Game18NConstString SuccessMessage => Game18NConstString.SuccessTheShellOnHasBeen;

    protected override Game18NConstString FailureMessage => Game18NConstString.TheUpgradeHasFailedAndThe;

    protected override Game18NConstString FixedMessage => Game18NConstString.MajorFailureTheUpgradeLevelHas;

    protected override Game18NConstString ProtectedSaveMessage => Game18NConstString.MajorFailureHoweverThePreventedThe;

    protected override bool AnnouncesResult => false;

    protected override bool ClosesWindow => false;

    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet)
    {
        if (LoadGear(session, packet) is not { ItemInstance: WearableInstance gear })
        {
            return null;
        }

        Game18NConstString? refusal = !gear.Item.IsHeroic ? Game18NConstString.TheShellUpgradeCanOnlyBe
            : gear.IsBoundToAnother(session.Character.CharacterId) ? Game18NConstString.ThatIsSomeoneElseSExclusive
            : gear.ShellLevel() >= shellUpgradeOptions.GetMaxLevel(gear) ? Game18NConstString.TheShellCannotBeUpgradedAs
            : shellUpgradeOptions.GetOpenOptions(gear).Count == 0 ? Game18NConstString.ShellUpgradeNotPossible
            : null;
        return refusal is { } message ? Refuse(I18NPackets.Msgi(MessageType.Default, message)) : null;
    }

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet)
    {
        if (LoadGear(session, packet) is not { ItemInstance: WearableInstance gear } source)
        {
            return null;
        }

        var level = gear.ShellLevel();
        var materials = Materials
            .Select(m => MaterialCost.Of(itemCatalog, m.Type, shellUpgradeService.GetMaterialCost(level, m.Used)))
            .Where(c => c.Amount > 0)
            .ToList();
        var gold = shellUpgradeService.GetGoldCost(level);
        if (Scroll is { } scroll)
        {
            materials.Add(MaterialCost.Of(itemCatalog, scroll.Material, 1) with { IsScroll = true });
            gold = gold * scroll.GoldPercent / 100;
        }

        return new UpgradeContext(source, null, gold, materials);
    }

    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx)
    {
        var gear = (WearableInstance)ctx.Source.ItemInstance;
        var level = gear.ShellLevel();
        var share = shellUpgradeOptions.GetOpenOptions(gear).Sum(o => o.Share);
        var success = shellUpgradeService.GetSuccessRate(level) * share / 100 + (Scroll?.SuccessBonus ?? 0);
        var percent = roll * 100;
        if (percent < success)
        {
            return UpgradeOutcome.Success;
        }

        if (Scroll is { SparedMaterialsChance: > 0 } scroll && Random.NextDouble() < scroll.SparedMaterialsChance)
        {
            return UpgradeOutcome.MaterialsSpared;
        }

        return percent >= success + shellUpgradeService.GetMajorFailureRate(level) ? UpgradeOutcome.Failure
            : Scroll == null ? UpgradeOutcome.Fixed
            : UpgradeOutcome.ProtectedSave;
    }

    protected override void ApplySuccess(UpgradeContext ctx)
    {
        var gear = (WearableInstance)ctx.Source.ItemInstance;
        gear.ShellUpgrades = [.. gear.ShellUpgrades ?? [], PickOption(gear)];
        gear.IsShellDissolved = false;
        gear.BoundCharacterId = ctx.Source.CharacterId;
    }

    protected override void ApplyFailure(ClientSession session, UpgradeContext ctx) { }

    // Which effect a major failure lowers is published nowhere: it is the one raised last here, like with a solvent.
    protected override void ApplyFixed(ClientSession session, UpgradeContext ctx) =>
        ((WearableInstance)ctx.Source.ItemInstance).LowerShell();

    protected override Task EmitOutcomeEffectsAsync(ClientSession session, UpgradeContext ctx, UpgradeOutcome outcome,
        List<IPacket> playerPackets)
    {
        var gear = (WearableInstance)ctx.Source.ItemInstance;
        playerPackets.Add(outcome switch
        {
            UpgradeOutcome.Success when gear.LastRaisedOption() is { } raised =>
                shellUpgradeOptions.GenerateScCompl(gear, raised, SuccessMessage),
            UpgradeOutcome.ProtectedSave => ScrollMessage(ProtectedSaveMessage),
            UpgradeOutcome.MaterialsSpared => ScrollMessage(Game18NConstString.TheShellUpgradeFailedButNone),
            _ => I18NPackets.Msgi(MessageType.Default, MsgMessageFor(outcome)),
        });
        // Fills the window's After list, beside the options the gear had.
        playerPackets.Add(shellUpgradeOptions.GenerateSuSuc(gear, OptionWindowState.Result));
        return Task.CompletedTask;
    }

    protected override IEnumerable<IPacket> BuildPocketRefresh(UpgradeContext ctx, UpgradeOutcome outcome) => [RefreshSource(ctx)];

    private short PickOption(WearableInstance gear)
    {
        var open = shellUpgradeOptions.GetOpenOptions(gear);
        var roll = Random.NextDouble() * open.Sum(o => o.Share);
        foreach (var (option, share) in open)
        {
            roll -= share;
            if (roll < 0)
            {
                return option.Type;
            }
        }

        return open[^1].Option.Type;
    }

    private MsgiPacket ScrollMessage(Game18NConstString message) => I18NPackets.Msgi(MessageType.Default, message, ItemArgument,
        itemCatalog.GetMaterialVNum(Scroll?.Material ?? MaterialType.None));

    private static InventoryItemInstance? LoadGear(ClientSession session, UpgradePacket packet) =>
        packet.InventoryType == PocketType.Equipment && LoadSource(session, packet) is
        {
            ItemInstance: WearableInstance
            {
                Item.EquipmentSlot: EquipmentType.MainWeapon or EquipmentType.SecondaryWeapon or EquipmentType.Armor,
                EquipmentOptions.Count: > 0
            }
        } source
            ? source
            : null;

    protected sealed record ShellScroll(MaterialType Material, double SuccessBonus = 0, double SparedMaterialsChance = 0, int GoldPercent = 100);
}
