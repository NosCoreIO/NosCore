using System.Threading.Tasks;
using NosCore.GameObject.Services.InventoryService;
using JetBrains.Annotations;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Services.FactionService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem;

// An egg's effect value names its Power of Protection: 1 and 2 change one player, 3 and 4 the
// whole family through its head.
[UsedImplicitly]
[OnItemEffect(ItemEffectType.ChangeFaction)]
public sealed class FactionEggHandler(IFamilyService familyService, IPubSubHub pubSubHub,
    IItemDeliveryService itemDelivery, IFactionService factionService)
{
    private const int IndividualAngelEgg = 1;
    private const int IndividualDemonEgg = 2;
    private const int FamilyAngelEgg = 3;
    private const int FamilyDemonEgg = 4;

    [UsedImplicitly]
    public async Task Handle(ItemUsedEvent evt)
    {
        var item = evt.InventoryItem.ItemInstance.Item;
        if (item.EffectValue is not (IndividualAngelEgg or IndividualDemonEgg or FamilyAngelEgg or FamilyDemonEgg))
        {
            return;
        }

        var session = evt.ClientSession;
        var character = session.Character;
        if (character.Hp <= 0
            || character.Inventory.LoadBySlotAndType(evt.InventoryItem.Slot, evt.InventoryItem.Type)?.ItemInstanceId
                != evt.InventoryItem.ItemInstanceId || evt.InventoryItem.ItemInstance.Amount <= 0)
        {
            return;
        }

        var forFamily = item.EffectValue is FamilyAngelEgg or FamilyDemonEgg;
        var faction = item.EffectValue is IndividualAngelEgg or FamilyAngelEgg ? FactionType.Angel : FactionType.Demon;
        if (Refusal(character, forFamily, faction) is { } refusal)
        {
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, refusal));
            return;
        }

        if (evt.Packet.Mode == 0)
        {
            await session.SendPacketAsync(new QnaiPacket
            {
                YesPacket = character.GenerateUseItem(evt.InventoryItem.Type.ToPocketType(), evt.InventoryItem.Slot, 1, 0),
                Question = faction == FactionType.Angel
                    ? Game18NConstString.MessageToChangeFactionToAngelWithPointsReset
                    : Game18NConstString.MessageToChangeFactionToDemonWithPointsReset
            });
            return;
        }

        if (evt.Packet.Mode != 1 || !character.Inventory.TryConsume(evt.InventoryItem, 1))
        {
            return;
        }

        await session.SendPacketAsync(character.Inventory.LoadBySlotAndType(evt.InventoryItem.Slot, evt.InventoryItem.Type)
            .GeneratePocketChange(evt.InventoryItem.Type.ToPocketType(), evt.InventoryItem.Slot));
        if (!forFamily)
        {
            await factionService.ChangeAsync(character, faction);
            return;
        }

        var changed = false;
        try
        {
            if (character.Family is { } family
                && await familyService.UpdateAsync(family.FamilyId, character.CharacterId, new FamilyChange { FamilyFaction = faction }, []))
            {
                changed = true;
                await pubSubHub.AnnounceAsync(new FamilyChangedData { FamilyId = family.FamilyId });
            }
        }
        finally
        {
            if (!changed)
            {
                await itemDelivery.ReturnConsumedAsync(character, evt.InventoryItem, 1);
            }
        }
    }

    private static Game18NConstString? Refusal(Ecs.PlayerComponentBundle character, bool forFamily, FactionType faction) =>
        (forFamily, character.Family) switch
        {
            (false, not null) => faction == FactionType.Angel
                ? Game18NConstString.FamilyMemberPlayerCanOnlyUseAngelEgg
                : Game18NConstString.FamilyMemberPlayerCanOnlyUseDemonEgg,
            (true, null) => faction == FactionType.Angel
                ? Game18NConstString.PlayerNotPartOfFamilyCanOnlyUseIndividualAngelEgg
                : Game18NConstString.PlayerNotPartOfFamilyCanOnlyUseIndividualDemonEgg,
            (true, { } family) when family.AuthorityOf(character.CharacterId) != FamilyAuthority.Head =>
                Game18NConstString.OnlyFamilyHeadAllowedToChangeFactions,
            _ when (forFamily ? character.Family?.FamilyFaction : character.Faction) == faction => faction == FactionType.Angel
                ? Game18NConstString.AlreadyAngelFaction
                : Game18NConstString.AlreadyDemonFaction,
            _ => null
        };
}
