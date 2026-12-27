//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NodaTime;
using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Mapping;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.Map;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Miniland;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MinilandService
{
    public class MinilandService(IMapInstanceAccessorService mapInstanceAccessorService,
            IFriendHub friendHttpClient, List<MapDto> maps,
            IDao<MinilandDto, Guid> minilandDao, IDao<MinilandObjectDto, Guid> minilandObjectsDao,
            IDao<PortalDto, int> portalDao, IMinilandRegistry minilandRegistry, IClock clock)
        : IMinilandService
    {
        public async Task EditAsync(ClientSession session, MLEditPacket packet)
        {
            var miniland = GetMiniland(session.Character.CharacterId);
            switch (packet.Type)
            {
                case MinilandEditType.Intro:
                    await session.SendPacketAsync(new MlintroPacket { Intro = packet.Introduction });
                    miniland.MinilandMessage = packet.Introduction?.CutTo(StringExtensions.ColumnLength);
                    await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.MinilandChanged));
                    break;

                case MinilandEditType.State:
                    switch (packet.State)
                    {
                        case MinilandState.Private:
                            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MinilandPrivate));
                            await SetStateAsync(session.Character.CharacterId, MinilandState.Private);
                            break;

                        case MinilandState.Lock:
                            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MinilandLocked));
                            await SetStateAsync(session.Character.CharacterId, MinilandState.Lock);
                            break;

                        case MinilandState.Open:
                            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MinilandPublic));
                            await SetStateAsync(session.Character.CharacterId, MinilandState.Open);
                            break;

                        default:
                            return;
                    }

                    break;
            }
        }

        public List<Portal> GetMinilandPortals(long characterId)
        {
            if (minilandRegistry.GetByCharacterId(characterId) is not { } minilandInfo
                || mapInstanceAccessorService.GetMapInstance(minilandInfo.MapInstanceId) is not { } miniland)
            {
                return [];
            }

            var portals = new List<Portal>();
            foreach (var entrance in minilandInfo.Entrances)
            {
                if (mapInstanceAccessorService.GetBaseMapById(entrance.SourceMapId) is not { } source)
                {
                    continue;
                }

                portals.Add(new Portal
                {
                    SourceX = entrance.SourceX,
                    SourceY = entrance.SourceY,
                    DestinationX = entrance.DestinationX,
                    DestinationY = entrance.DestinationY,
                    Type = PortalType.Miniland,
                    SourceMapId = entrance.SourceMapId,
                    DestinationMapId = entrance.DestinationMapId,
                    DestinationMapInstanceId = miniland.MapInstanceId,
                    SourceMapInstanceId = source.MapInstanceId
                });
            }

            return portals;
        }

        public Miniland GetMiniland(long characterId)
        {
            var miniland = minilandRegistry.GetByCharacterId(characterId);
            if (miniland != null)
            {
                return miniland;
            }

            throw new InvalidOperationException(
                $"No Miniland registered for character {characterId}. InitializeAsync should have registered one at login — a missing registration means login didn't complete.");
        }

        public async Task<Guid?> DeleteMinilandAsync(long characterId)
        {
            if (minilandRegistry.GetByCharacterId(characterId) is not { } minilandInfo)
            {
                return null;
            }

            // A visitor can still earn the owner a box between the owner's save and this point.
            _ = await MapExecutor.StepAwayAsync(() => minilandObjectsDao.TryInsertOrUpdateAsync(PlacedObjects(minilandInfo)));

            if (minilandRegistry.Unregister(characterId, out var removedMiniland))
            {
                return removedMiniland?.MapInstanceId;
            }

            return null;
        }

        public async Task SaveAsync(long characterId)
        {
            var miniland = GetMiniland(characterId);
            await minilandDao.TryInsertOrUpdateAsync((MinilandDto)miniland).OrFailAsync("Miniland upsert");
            await minilandObjectsDao.TryInsertOrUpdateAsync(PlacedObjects(miniland)).OrFailAsync("MinilandObject upsert");
        }

        private IEnumerable<MinilandObjectDto> PlacedObjects(Miniland miniland) =>
            mapInstanceAccessorService.GetMapInstance(miniland.MapInstanceId)?.MapDesignObjects.Values.ToList()
            ?? Enumerable.Empty<MapDesignObject>();

        public async Task<Miniland> InitializeAsync(PlayerComponentBundle player, IMapInstanceGeneratorService generator)
        {
            var characterId = player.CharacterId;

            // Selecting the character again keeps the miniland it already has; a second map
            // instance would never be registered under the character and so never removed.
            var existing = minilandRegistry.GetByCharacterId(characterId);
            if (existing != null && mapInstanceAccessorService.GetMapInstance(existing.MapInstanceId) != null)
            {
                return existing;
            }

            var minilandInfoDto = await minilandDao.FirstOrDefaultAsync(s => s.OwnerId == characterId);
            if (minilandInfoDto == null)
            {
                minilandInfoDto = await minilandDao.TryInsertOrUpdateAsync(new MinilandDto
                {
                    MinilandId = Guid.NewGuid(),
                    State = MinilandState.Open,
                    MinilandMessage = ((short)Game18NConstString.Welcome).ToString(),
                    OwnerId = characterId,
                    WelcomeMusicInfo = 3800
                });
                if (minilandInfoDto == null)
                {
                    minilandInfoDto = await minilandDao.FirstOrDefaultAsync(s => s.OwnerId == characterId)
                        ?? throw new InvalidOperationException(
                            $"Miniland row for character {characterId} could not be created or re-read after upsert failure.");
                }
            }

            var entrances = await portalDao.Where(s => s.Type == PortalType.Miniland).ToListAsync();
            var map = maps.First(s => s.MapId == entrances.First().DestinationMapId);
            var miniland = generator.CreateMapInstance(GameObjectMapper.ToMap(map), Guid.NewGuid(), map.ShopAllowed,
                MapInstanceType.NormalInstance);

            var minilandInfo = GameObjectMapper.ToMiniland(minilandInfoDto);
            minilandInfo.MapInstanceId = miniland.MapInstanceId;
            minilandInfo.CharacterName = player.Name;
            minilandInfo.Entrances = entrances;

            minilandRegistry.Register(characterId, minilandInfo);
            await generator.AddMapInstanceAsync(miniland);
            await miniland.StartLifeAsync();

            var listobjects = player.Inventory.Values.Where(s => s.Type == NoscorePocketType.Miniland).ToArray();
            var idlist = listobjects.Select(s => s.Id).ToList();
            var minilandObjectsDto = await minilandObjectsDao.Where(s => idlist.Contains((Guid)s.InventoryItemInstanceId)).ToListAsync();
            foreach (var mlobjdto in minilandObjectsDto)
            {
                var mlobj = GameObjectMapper.ToMapDesignObject(mlobjdto);
                AddMinilandObject(mlobj, characterId,
                    listobjects.First(s => s.Id == mlobjdto.InventoryItemInstanceId));
            }

            return minilandInfo;
        }

        public async Task SetStateAsync(long characterId, MinilandState state)
        {
            var ml = minilandRegistry.GetByCharacterId(characterId) ?? throw new ArgumentException();
            var miniland = mapInstanceAccessorService.GetMapInstance(ml.MapInstanceId);
            ml.State = state;
            if (miniland == null)
            {
                return;
            }

            var closed = I18NPackets.Infoi(Game18NConstString.KickOwnerClosedTheMiniland);
            switch (ml.State)
            {
                case MinilandState.Open:
                    return;
                case MinilandState.Private:
                    {
                        List<long> friends = (await friendHttpClient.GetFriendsAsync(characterId))
                            .Select(s => s.CharacterId)
                            .ToList();
                        await miniland.KickAsync(p => p.CharacterId != characterId && !friends.Contains(p.CharacterId), closed);
                        break;
                    }
                default:
                    await miniland.KickAsync(p => p.CharacterId != characterId, closed);
                    break;
            }
        }

        public Miniland? GetMinilandFromMapInstanceId(Guid mapInstanceId)
        {
            return minilandRegistry.GetByMapInstanceId(mapInstanceId);
        }

        public void AddMinilandObject(MapDesignObject mapObject, long characterId, InventoryItemInstance minilandobject)
        {
            if (minilandRegistry.GetByCharacterId(characterId) is not { } minilandInfo
                || mapInstanceAccessorService.GetMapInstance(minilandInfo.MapInstanceId) is not { } miniland)
            {
                return;
            }

            mapObject.Effect =
                (short)(minilandobject.ItemInstance?.Item?.EffectValue ?? minilandobject.ItemInstance?.Design ?? 0);
            mapObject.Width = minilandobject.ItemInstance?.Item?.Width ?? 0;
            mapObject.Height = minilandobject.ItemInstance?.Item?.Height ?? 0;
            mapObject.IsWarehouse = minilandobject.ItemInstance?.Item?.IsWarehouse ?? false;
            mapObject.InventoryItemInstanceId = minilandobject.Id;
            mapObject.InventoryItemInstance = minilandobject;
            mapObject.Slot = minilandobject.Slot;

            if (minilandobject.ItemInstance?.Item?.ItemType == ItemType.House)
            {
                switch (minilandobject.ItemInstance.Item.ItemSubType)
                {
                    case 0:
                        mapObject.MapX = 24;
                        mapObject.MapY = 6;
                        break;

                    case 1:
                        mapObject.MapX = 21;
                        mapObject.MapY = 4;
                        break;

                    case 2:
                        mapObject.MapX = 31;
                        mapObject.MapY = 3;
                        break;
                }
            }

            minilandobject.ItemInstance?.StartUsageTime(clock.GetCurrentInstant());
            miniland.MapDesignObjects.TryAdd(minilandobject.Id, mapObject);
            minilandInfo.MaxVisitors = VisitorsAllowed(miniland);
        }

        // A house that lets more people in than an empty miniland says how many where a warehouse says its slots.
        private static byte VisitorsAllowed(MapInstance miniland) =>
            (byte)miniland.MapDesignObjects.Values
                .Select(s => s.InventoryItemInstance?.ItemInstance.Item)
                .Where(s => s is { ItemType: ItemType.House, IsWarehouse: false })
                .Select(s => s?.MinilandObjectPoint ?? 0)
                .Append(Miniland.DefaultMaxVisitors)
                .Max();

        public bool IsInstalled(long characterId, InventoryItemInstance item) =>
            item.Type == NoscorePocketType.Miniland && GetInstalledObjects(characterId).ContainsKey(item.Id);

        public IReadOnlyDictionary<Guid, MapDesignObject> GetInstalledObjects(long characterId) =>
            minilandRegistry.GetByCharacterId(characterId) is { } miniland
            && mapInstanceAccessorService.GetMapInstance(miniland.MapInstanceId) is { } map
                ? map.MapDesignObjects
                : ImmutableDictionary<Guid, MapDesignObject>.Empty;

        public async Task<MapDesignObject?> RemoveMinilandObjectAsync(long characterId, InventoryItemInstance minilandobject)
        {
            if (minilandRegistry.GetByCharacterId(characterId) is not { } minilandInfo
                || mapInstanceAccessorService.GetMapInstance(minilandInfo.MapInstanceId) is not { } miniland
                || !miniland.MapDesignObjects.TryRemove(minilandobject.Id, out var mapObject))
            {
                return null;
            }

            // An object placed since the last save has no row yet, which the DAO reports like a failure.
            _ = await MapExecutor.StepAwayAsync(() => minilandObjectsDao.TryDeleteAsync(mapObject.MinilandObjectId));
            minilandInfo.MaxVisitors = VisitorsAllowed(miniland);
            return mapObject;
        }
    }
}
