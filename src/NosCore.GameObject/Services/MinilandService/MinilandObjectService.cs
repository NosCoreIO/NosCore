//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.GameObject.Map;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.WarehouseService;
using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Services.MinilandService
{
    public interface IMinilandObjectService
    {
        Task RemoveAsync(ClientSession session, short slot);

        // Places the object at x, y; a house replaces the one of the same kind already standing.
        Task AddAsync(ClientSession session, short slot, short x, short y);

        // Shows a minigame's record window, or opens the owner's warehouse.
        Task UseAsync(ClientSession session, short slot);
    }

    public class MinilandObjectService(IMinilandService minilandProvider, IPersonalWarehouseService warehouseService,
            IMinigameRewardService minigameRewards) : IMinilandObjectService
    {
        public async Task AddAsync(ClientSession session, short slot, short x, short y)
        {
            if (minilandProvider.GetMiniland(session.Character.CharacterId).MapInstanceId != session.Character.MapInstance.MapInstanceId)
            {
                return;
            }

            var minilandobject =
                session.Character.Inventory.LoadBySlotAndType(slot, NoscorePocketType.Miniland);
            if (minilandobject == null)
            {
                return;
            }

            if (session.Character.MapInstance.MapDesignObjects.ContainsKey(minilandobject.Id))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.YouAlreadyHaveThisMinilandObject));
                return;
            }

            if (minilandProvider.GetMiniland(session.Character.CharacterId).State != MinilandState.Lock)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.InstallationOnlyLockMode));
                return;
            }

            if (minilandobject.ItemInstance?.Item?.ItemType == ItemType.Terrace && !HasMainHouse(session.Character.MapInstance))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MustBuildHouseFirst));
                return;
            }

            var minilandobj = new MapDesignObject
            {
                MinilandObjectId = Guid.NewGuid(),
                MapX = x,
                MapY = y
            };


            if (minilandobject.ItemInstance?.Item?.ItemType == ItemType.House)
            {
                var min = session.Character.MapInstance.MapDesignObjects
                    .FirstOrDefault(s => (s.Value.InventoryItemInstance?.ItemInstance?.Item?.ItemType == ItemType.House) &&
                        (s.Value.InventoryItemInstance.ItemInstance.Item.ItemSubType ==
                            minilandobject.ItemInstance.Item.ItemSubType)).Value;
                if (min != null)
                {
                    await RemoveAsync(session, min.InventoryItemInstance?.Slot ?? 0);
                }
            }

            minilandProvider.AddMinilandObject(minilandobj, session.Character.CharacterId, minilandobject);

            await session.SendPacketAsync(minilandobj.GenerateEffect());
            await session.SendPacketAsync(new MinilandPointPacket
            { MinilandPoint = minilandProvider.GetMiniland(session.Character.CharacterId).MinilandPoint, Unknown = 100 });
            await session.SendPacketAsync(minilandobj.GenerateMapDesignObject());
        }

        private static bool HasMainHouse(MapInstance miniland) =>
            miniland.MapDesignObjects.Values.Any(s => s.InventoryItemInstance?.ItemInstance?.Item is { ItemType: ItemType.House, ItemSubType: 0 });

        public async Task UseAsync(ClientSession session, short slot)
        {
            var miniland = minilandProvider.GetMiniland(session.Character.CharacterId);
            var minilandObject =
                session.Character.MapInstance.MapDesignObjects.Values.FirstOrDefault(s =>
                    s.Slot == slot);
            if (minilandObject?.InventoryItemInstance?.ItemInstance is not { } instance)
            {
                return;
            }

            if (!instance.Item.IsWarehouse)
            {
                var maximums = minigameRewards.GetMaximumScores(instance.Item.MinigameType ?? MinigameType.Quarry);
                await session.SendPacketAsync(new MloInfoPacket
                {
                    IsOwner = miniland.MapInstanceId == session.Character.MapInstanceId,
                    ObjectVNum = instance.ItemVNum,
                    Slot = (byte)slot,
                    MinilandPoints = miniland.MinilandPoint,
                    LawDurability = instance.DurabilityPoint < 1000,
                    IsFull = minilandObject.HasFullBox,
                    MinigamePoints = maximums.Select((max, level) => new MloInfoPacketSubPacket
                    {
                        MinimumPoints = level == 0 ? 0 : maximums[level - 1] + 1,
                        MaximumPoints = max
                    }).ToArray()
                });
            }
            else if (minilandObject.InventoryItemInstance.CharacterId == session.Character.CharacterId)
            {
                await warehouseService.OpenAsync(session, WarehouseType.Warehouse);
            }
        }

        public async Task RemoveAsync(ClientSession session, short slot)
        {
            var minilandobject =
                session.Character.Inventory.LoadBySlotAndType(slot, NoscorePocketType.Miniland);
            if (minilandobject == null)
            {
                return;
            }

            if (minilandProvider.GetMiniland(session.Character.CharacterId).State != MinilandState.Lock)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.RemoveOnlyLockMode));
                return;
            }

            if (session.Character.MapInstance.MapDesignObjects.TryGetValue(minilandobject.Id, out var placed)
                && Enumerable.Range(0, MapDesignObject.HighestBoxTier + 1).Any(tier => placed.BoxAmount(tier) > 0))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotDeleteMinigameWithEarnings));
                return;
            }

            if (!session.Character.MapInstance.MapDesignObjects.ContainsKey(minilandobject.Id)
                || await minilandProvider.RemoveMinilandObjectAsync(session.Character.CharacterId, minilandobject) is not { } minilandObject)
            {
                return;
            }

            await session.SendPacketAsync(minilandObject.GenerateEffect(true));
            await session.SendPacketAsync(new MinilandPointPacket
            { MinilandPoint = minilandProvider.GetMiniland(session.Character.CharacterId).MinilandPoint, Unknown = 100 });
            await session.SendPacketAsync(minilandObject.GenerateMapDesignObject(true));
        }
    }
}
