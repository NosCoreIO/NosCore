//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using System.Collections.Generic;
using System.Threading.Tasks;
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
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.GameObject.Services.ShellUpgradeOptionService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.UpgradeService;

// Rolls the values of a shell's options again; the options and their upgrades stay.
[UsedImplicitly]
public sealed class ShellEngravingOperation(IInventoryService inventoryService, IRandomProvider random,
        IPlayerActionLogService playerActionLog, IShellOptionService shellOptions,
        IShellUpgradeOptionService shellUpgradeOptions, IItemCatalog itemCatalog)
    : UpgradeOperation(inventoryService, random, playerActionLog), IItemOpenedUpgradeOperation
{
    public override UpgradePacketType Kind => UpgradePacketType.EngraveShell;

    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    protected override Game18NConstString SuccessMessage => Game18NConstString.TheShellEngravingIsComplete;

    protected override Game18NConstString FailureMessage => Game18NConstString.TheEffectStatsCouldNotBe;

    protected override bool AnnouncesResult => false;

    protected override bool ClosesWindow => false;

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.ShellEngravingPen;

    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet)
    {
        if (LoadShelledGear(session, packet) is not { ItemInstance: WearableInstance gear })
        {
            return null;
        }

        Game18NConstString? refusal = !gear.Item.IsHeroic ? Game18NConstString.TheShellEngravingCanOnlyBe
            : gear.IsBoundToAnother(session.Character.CharacterId) ? Game18NConstString.ThatIsSomeoneElseSExclusive
            : gear.AppliedShellLevel is null ? FailureMessage
            : null;
        return refusal is { } message ? Refuse(I18NPackets.Msgi(MessageType.Default, message)) : null;
    }

    protected override UpgradeContext? TryPrepareContext(ClientSession session, UpgradePacket packet) =>
        LoadShelledGear(session, packet) is { ItemInstance: WearableInstance { AppliedShellLevel: { } shellLevel } } source
            ? new UpgradeContext(source, null, 0, [MaterialCost.Of(itemCatalog, MaterialType.ShellEngravingPen, 1)], shellLevel)
            : null;

    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx) => UpgradeOutcome.Success;

    protected override void ApplySuccess(UpgradeContext ctx)
    {
        var gear = (WearableInstance)ctx.Source.ItemInstance;
        gear.ChangeOptions(shellOptions.Reroll(gear, ctx.Data<byte>()));
    }

    protected override void ApplyFailure(ClientSession session, UpgradeContext ctx) { }

    protected override Task EmitOutcomeEffectsAsync(ClientSession session, UpgradeContext ctx, UpgradeOutcome outcome,
        List<IPacket> playerPackets)
    {
        playerPackets.Add(I18NPackets.Msgi(MessageType.Default, SuccessMessage));
        playerPackets.Add(shellUpgradeOptions.GenerateSuSuc((WearableInstance)ctx.Source.ItemInstance, OptionWindowState.Result));
        return Task.CompletedTask;
    }

    protected override IEnumerable<IPacket> BuildPocketRefresh(UpgradeContext ctx, UpgradeOutcome outcome) => [RefreshSource(ctx)];
}
