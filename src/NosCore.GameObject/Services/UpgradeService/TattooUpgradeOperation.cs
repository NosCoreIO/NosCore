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
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.GameObject.Services.UpgradeService;

// The tattooist's upgrade window works on a worn tattoo. Its first mode is the plain upgrade roll; its
// second spends a Tattoo Remover to take the tattoo off.
[UsedImplicitly]
public sealed class TattooUpgradeOperation(IInventoryService inventoryService, IRandomProvider random, IPlayerActionLogService playerActionLog, ISkillService skillService,
        ITattooUpgradeService tattooUpgradeService, IItemCatalog itemCatalog, IClock clock)
    : TattooUpgradeOperationBase(inventoryService, random, playerActionLog, skillService, tattooUpgradeService, itemCatalog, clock)
{
    private const byte UpgradeMode = 1;
    private const byte RemovalMode = 2;

    public override UpgradePacketType Kind => UpgradePacketType.UpgradeTattoo;

    public override NpcDialogWindow Window => NpcDialogWindow.Upgrade;

    public override NpcService? Service => NpcService.TattooUpgrade;

    public override Task<IReadOnlyList<IPacket>> ExecuteAsync(ClientSession session, UpgradePacket packet)
    {
        if (session.Character.InExchangeOrShop || FindTattoo(session, packet) is not { } tattoo)
        {
            return Task.FromResult<IReadOnlyList<IPacket>>([]);
        }

        return (byte)packet.InventoryType switch
        {
            UpgradeMode => UpgradeAsync(session, tattoo, safeguardVNum: null),
            RemovalMode => RemoveAsync(session, tattoo),
            _ => Task.FromResult<IReadOnlyList<IPacket>>([]),
        };
    }

    private async Task<IReadOnlyList<IPacket>> RemoveAsync(ClientSession session, CharacterSkill tattoo)
    {
        var character = session.Character;
        if (IsCoolingDown(session))
        {
            return Refuse(Game18NConstString.AbleToRemoveTattooWhenCooldownOff);
        }

        var remover = ItemCatalog.GetMaterialVNum(MaterialType.TattooRemover);
        if (character.Inventory.CountItem(remover) < 1)
        {
            return [I18NPackets.Infoi(Game18NConstString.NotEnoughIngredients), .. Close()];
        }

        await SkillService.RemoveTattooAsync(character, tattoo);
        var spent = InventoryService.RemoveItemAmountByVNum(character, remover, 1);
        return
        [
            I18NPackets.Msgi(MessageType.Default, Game18NConstString.TattooRemoved, SkillArgument, tattoo.SkillVNum),
            .. Close(),
            .. spent,
            character.GenerateSki(character.UseSp),
        ];
    }
}
