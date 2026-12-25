//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ClientPackets.Inventory;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.InventoryService
{
    public interface IItemUseService
    {
        Task UseAsync(ClientSession session, UseItemPacket useItemPacket);
    }

    public class ItemUseService(IGameEventDispatcher gameEvents, IBuffService buffService) : IItemUseService
    {
        public Task UseAsync(ClientSession session, UseItemPacket useItemPacket)
        {
            var inv = session.Character.Inventory.LoadBySlotAndType(
                useItemPacket.Slot, useItemPacket.Type.ToNoscorePocketType());
            if (inv?.ItemInstance?.Item == null
                || buffService.HasEffect(session.Character, BCardEffect.TimeCircleSkillsItemCannotBeUsed))
            {
                return Task.CompletedTask;
            }

            if (session.Character.MapInstance is { Kind.AllowsItems: false })
            {
                return session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotUseThisItemWhileTransformed));
            }

            if (session.Character.IsVehicled && !WorksOnAMount(inv.ItemInstance.Item))
            {
                return session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.OnlyPotionInVehicle));
            }

            if (inv.ItemInstance.Item.OnlyInTalentArena
                && session.Character.MapInstance is not { MapInstanceType: MapInstanceType.TalentArenaMapInstance })
            {
                return session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CanNotBeUsedHere));
            }

            return gameEvents.RaiseAsync(new ItemUsedEvent(session, inv, useItemPacket));
        }

        private static bool WorksOnAMount(Item item) =>
            item.Type is not (NoscorePocketType.Main or NoscorePocketType.Etc)
            || item.ItemType is ItemType.Potion or ItemType.Snack
            || item is { ItemType: ItemType.Event, Hp: > 0 } or { ItemType: ItemType.Event, Mp: > 0 }
            || item.Effect is ItemEffectType.Vehicle or ItemEffectType.SpeedBooster or ItemEffectType.CostumeScroll;
    }
}
