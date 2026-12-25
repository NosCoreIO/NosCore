//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using NosCore.Algorithm.SpUpgradeService;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.PlayerActionLogService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.UpgradeService;

// Each scroll makes the upgrade of a card at one level certain, for the materials a plain upgrade takes.
[UsedImplicitly]
public sealed class DivineSpUpgradeOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog,
        ISpUpgradeService spUpgradeService, IItemCatalog itemCatalog, IUpgradeAnnouncementService announcements,
        IFamilyLogService familyLog)
    : SpUpgradeOperationBase(inventoryService, random, playerActionLog, spUpgradeService, itemCatalog, announcements, familyLog), IItemOpenedUpgradeOperation
{
    private const byte LevelArgument = 4;

    public override UpgradePacketType Kind => UpgradePacketType.UpgradeSpNoProtection;

    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    // From 10 on the card window shows a certain upgrade.
    public short? WindowArgument => 10;

    protected override bool IsProtected => false;

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.DivineSpUpgradeScroll;

    protected override IReadOnlyList<IPacket>? TryReject(ClientSession session, UpgradePacket packet)
    {
        if (this.OpeningItem(session.Character) is not { } scroll)
        {
            return [I18NPackets.Infoi(Game18NConstString.NotEnoughIngredients)];
        }

        return base.TryReject(session, packet)
            ?? (LoadCard(session, packet)?.ItemInstance is SpecialistInstance card && card.Upgrade != scroll.EffectValue
                ? [session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CanUpgradeSpecialistCardsOfLevel, LevelArgument, scroll.EffectValue)]
                : null);
    }

    protected override IReadOnlyList<MaterialCost> MaterialCosts(SpecialistInstance card) =>
        [.. base.MaterialCosts(card), new MaterialCost(ScrollVNum(card.Upgrade), 1)];

    protected override UpgradeOutcome DetermineOutcome(double roll, UpgradeContext ctx) => UpgradeOutcome.Success;

    private short ScrollVNum(byte upgrade) =>
        ItemCatalog.GetItemsWithEffect(ItemEffectType.DivineSpUpgradeScroll).FirstOrDefault(i => i.EffectValue == upgrade)?.VNum ?? 0;
}
