//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Algorithm.TattooUpgradeService;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.UpgradeService;

// The window a Tattoo Safeguard Scroll opens: the same upgrade as at the tattooist, with one scroll spent
// on each attempt so that a major failure keeps the tattoo's level.
[UsedImplicitly]
public sealed class TattooSafeguardOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog, ISkillService skillService,
        ITattooUpgradeService tattooUpgradeService, IItemCatalog itemCatalog, IClock clock)
    : TattooUpgradeOperationBase(inventoryService, random, playerActionLog, skillService, tattooUpgradeService, itemCatalog, clock), IItemOpenedUpgradeOperation
{
    private const byte ProtectedUpgradeMode = 3;

    public override UpgradePacketType Kind => UpgradePacketType.UpgradeTattooProtected;

    public override NpcDialogWindow Window => NpcDialogWindow.UpgradeScroll;

    public override NpcService? Service => null;

    public bool IsOpenedBy(ItemDto item) => item.Effect == ItemEffectType.TattooSafeguardScroll;

    public override Task<IReadOnlyList<IPacket>> ExecuteAsync(ClientSession session, UpgradePacket packet)
    {
        var character = session.Character;
        if (character.InExchangeOrShop || (byte)packet.InventoryType != ProtectedUpgradeMode
            || FindTattoo(session, packet) is not { } tattoo)
        {
            return Task.FromResult<IReadOnlyList<IPacket>>([]);
        }

        var scroll = character.Inventory.Values.Select(i => i.ItemInstance.Item)
            .Where(IsOpenedBy)
            .MinBy(i => i.VNum);
        return scroll is null
            ? Task.FromResult<IReadOnlyList<IPacket>>(Refuse(Game18NConstString.NoTattooSafeScroll))
            : UpgradeAsync(session, tattoo, scroll.VNum);
    }
}
