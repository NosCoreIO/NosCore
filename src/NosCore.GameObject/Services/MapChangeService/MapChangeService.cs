
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NodaTime;
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Algorithm.SkillPointService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Core.I18N;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MovementService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.MapChangeService
{
    public class MapChangeService(ILevelService levelService, IMapInstanceAccessorService mapInstanceAccessorService,
            IClock clock,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, IMinilandService minilandProvider, ILogger<MapChangeService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguageLocalizer, IGameLanguageLocalizer gameLanguageLocalizer,
            ISessionRegistry sessionRegistry, IGameEventDispatcher gameEvents,
            ScriptedInstanceService.IScriptedInstanceService scriptedInstanceService,
            BattleService.IBattleStatsProvider battleStatsProvider,
            FactionWarService.IFactionWarService factionWarService,
            ChannelService.IChannelService channelService, IRandomProvider random,
            MateService.IPartnerSkillCatalog partnerSkillCatalog, ExchangeService.IExchangeService exchangeService)
        : IMapChangeService
    {
        public async Task ChangeMapAsync(ClientSession session, short? mapId = null, short? mapX = null, short? mapY = null)
        {
            if (!session.HasPlayerEntity)
            {
                return;
            }

            var mapInstance = mapId != null
                ? mapInstanceAccessorService.GetBaseMapById((short)mapId)
                : session.Character.MapInstance;
            if (mapInstance == null)
            {
                logger.LogError(
                    logLanguageLocalizer[LogLanguageKey.MAP_DONT_EXIST]);
                return;
            }

            if (await channelService.TryMoveToHostAsync(session, mapInstance,
                    mapX ?? session.Character.MapX, mapY ?? session.Character.MapY))
            {
                return;
            }

            await ChangeMapInstanceAsync(session, mapInstance.MapInstanceId, mapX, mapY);
        }

        public async Task ChangeMapAsync(ClientSession session, short mapId, short mapX, short mapY, IPacket arrivalNotice)
        {
            if (MapExecutor.IsInsideAny)
            {
                RunDetached(() => ChangeMapAsync(session, mapId, mapX, mapY, arrivalNotice));
                return;
            }

            await ChangeMapAsync(session, mapId, mapX, mapY);
            await session.SendPacketAsync(arrivalNotice);
        }

        public async Task ChangeMapInstanceAsync(ClientSession session, Guid mapInstanceId, int? mapX = null, int? mapY = null)
        {
            // A packet handler moving its own player gives its map back for the move and carries
            // on on the new map. Other work running on a map, including a handler moving someone
            // else, must not wait for a session; the change runs in the background and takes that
            // player's packet lock there.
            if (MapExecutor.IsInsideAny)
            {
                if (MapExecutor.CanStepAway && session.PacketLock.IsHeld)
                {
                    await MapExecutor.StepAwayAsync(() => ChangeMapInstanceAsync(session, mapInstanceId, mapX, mapY),
                        () => session.HasPlayerEntity ? session.Character.MapInstance?.Executor : null);
                    return;
                }

                RunDetached(() => ChangeMapInstanceAsync(session, mapInstanceId, mapX, mapY));
                return;
            }

            using (await session.PacketLock.AcquireUnlessHeldAsync())
            {
                if (!session.Player.TryBeginMapChange())
                {
                    return;
                }

                try
                {
                    await ChangeMapInstanceClaimedAsync(session, mapInstanceId, mapX, mapY);
                }
                finally
                {
                    session.Player.EndMapChange();
                }
            }
        }

        private void RunDetached(Func<Task> work)
        {
            using (ExecutionContext.SuppressFlow())
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await work();
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, logLanguage[LogLanguageKey.ERROR_CHANGE_MAP]);
                        NosCoreMetrics.RecordFailure(FailureBoundary.MapChange);
                    }
                });
            }
        }

        private async Task ChangeMapInstanceClaimedAsync(ClientSession session, Guid mapInstanceId, int? mapX, int? mapY)
        {
            if (!session.HasPlayerEntity)
            {
                return;
            }

            var character = session.Character;
            if (character.MapInstance == null)
            {
                return;
            }

            character.IsChangingMapInstance = true;
            try
            {
                if (character.Shop != null)
                {
                    await character.CloseShopAsync();
                }

                // A trade only settles between two players on the same map. It is closed before leaving,
                // while no map's work is held, since closing it also writes the partner left behind.
                if (character.InExchange)
                {
                    await exchangeService.CancelExchangeAsync(session);
                }

                var currentMapInstance = character.MapInstance;
                var newMapInstance = mapInstanceAccessorService.GetMapInstance(mapInstanceId);
                if (newMapInstance == null || newMapInstance.Executor.IsClosed)
                {
                    logger.LogError(logLanguageLocalizer[LogLanguageKey.MAP_DONT_EXIST]);
                    return;
                }

                // A warehouse only stays usable on the map where it was opened.
                character.CloseWarehouses();

                var characterId = character.CharacterId;

                if (newMapInstance.Kind.IsOpenWorld)
                {
                    character.MapId = newMapInstance.Map.MapId;
                    if ((mapX != null) && (mapY != null))
                    {
                        character.MapX = (short)mapX;
                        character.MapY = (short)mapY;
                    }
                }

                // On entering the game the player is not on a map yet, so there is nothing to leave.
                var wasOnMap = session.Channel?.Id != null && currentMapInstance.Sessions.Remove(session.Channel);
                if (wasOnMap)
                {
                    await session.SendPacketAsync(currentMapInstance.GenerateCMap(false));
                    currentMapInstance.LastUnregister = clock.GetCurrentInstant();
                    await currentMapInstance.SendPacketAsync(character.GenerateOut(), new EveryoneBut(session.ConnectedChannel.Id));
                }

                // The team walks over with its owner, keeping its buffs and cooldowns; the others stay behind.
                var teamMates = character.Mates.Values.Where(s => s.IsTeamMember && s.RevivesAt == null).ToList();
                var placement = MatePlacement.Arrange(mapX != null ? (short)mapX : character.PositionX,
                    mapY != null ? (short)mapY : character.PositionY, newMapInstance.Map,
                    character.IsVehicled ? [] : teamMates);
                foreach (var mate in character.Mates.Values)
                {
                    if (placement.Any(p => p.Mate == mate) && mate.Entity is { } entity && entity.World == currentMapInstance.EcsWorld)
                    {
                        await currentMapInstance.SendPacketAsync(entity.GenerateOut());
                        continue;
                    }

                    await mate.DespawnAsync(currentMapInstance);
                }

                // Holding both maps keeps their own work away from the player while they move;
                // holding both worlds keeps everything else away for the copy itself.
                var leaving = currentMapInstance.Executor.IsClosed ? newMapInstance.Executor : currentMapInstance.Executor;
                var moved = false;
                await MapExecutor.RunExclusiveAsync(leaving, newMapInstance.Executor, () =>
                {
                    moved = MovePlayer(session, currentMapInstance, newMapInstance, mapX, mapY, placement);
                    return Task.CompletedTask;
                });
                if (!moved)
                {
                    return;
                }

                if (wasOnMap)
                {
                    await session.SendPacketAsync(new MapOutPacket());
                }

                if (currentMapInstance.Sessions.Count == 0)
                {
                    currentMapInstance.IsSleeping = true;
                }

                var abandonedRun = scriptedInstanceService.GetRun(currentMapInstance.MapInstanceId);

                character = session.Character;

                if (abandonedRun != null && scriptedInstanceService.GetRun(mapInstanceId) != abandonedRun)
                {
                    await scriptedInstanceService.DisposeIfEmptyAsync(abandonedRun);
                }

                character.Group.LeaveGroup(character);
                character.Group.JoinGroup(character);

                var fairy = character.Inventory.LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)?.ItemInstance as WearableInstance;
                var group = character.Group;
                var channelId = character.Channel?.Id;
                var titInfoPacket = character.GenerateTitInfo();
                var accountLanguage = character.AccountLanguage;
                var invisible = character.Invisible;
                var arrivedAt = clock.GetCurrentInstant();
                var authority = character.Authority;

                await session.SendPacketAsync(character.GenerateCInfo(gameLanguageLocalizer));
                if (!wasOnMap)
                {
                    await session.SendPacketAsync(new CInfoResetPacket());
                }

                await session.SendPacketAsync(character.GenerateCMode());
                character.RefreshWornEffect();
                await session.SendPacketAsync(character.GenerateEq());
                await session.SendPacketAsync(character.GenerateEquipment());
                await session.SendPacketAsync(levelService.GenerateLev(character));
                await session.SendPacketAsync(character.GenerateStat());
                // A map shown on another map's grid (a soulstone room) has the client load that grid, and the
                // c_map below names the map itself.
                await session.SendPacketAsync(character.GenerateAt(newMapInstance.Map.GridMapId ?? newMapInstance.Map.MapId, newMapInstance.Map.Music, newMapInstance.MapType));
                await session.SendPacketAsync(character.GenerateCond());
                // The map's broadcast below reaches only those already on it, so the arriving player gets their own.
                await session.SendPacketAsync(titInfoPacket);
                await session.SendPacketAsync(newMapInstance.GenerateCMap(true));
                await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
                await session.SendPacketAsync(character.GenerateCharSc());
                await session.SendPacketAsync(character.GenerateGidx());
                await session.SendPacketAsync(character.GeneratePairy(fairy));
                await session.SendPacketAsync(character.GenerateMinipet());
                await session.SendPacketsAsync(newMapInstance.MapDesignObjects.Values.Select(mp => mp.GenerateEffect()));

                if (newMapInstance.Kind.IsOpenWorld)
                {
                    await session.SendPacketsAsync(scriptedInstanceService.GenerateWp(newMapInstance.Map.MapId, character.Level,
                        character.CompletedTimeSpaces ?? ImmutableHashSet<short>.Empty));
                    await session.SendPacketsAsync(scriptedInstanceService.GenerateRaidGates(newMapInstance.Map.MapId));
                }

                if (newMapInstance.IsAct4)
                {
                    await session.SendPacketAsync(factionWarService.GenerateFc(character));
                    if (factionWarService.GenerateRaidGate(character) is { } raidGate)
                    {
                        await session.SendPacketAsync(raidGate);
                    }
                }

                var minilandPortals = minilandProvider
                    .GetMinilandPortals(characterId)
                    .Where(s => s.SourceMapInstanceId == mapInstanceId)
                    .ToList();
                if (minilandPortals.Count > 0)
                {
                    await session.SendPacketsAsync(minilandPortals.Select(s => s.GenerateGp()));
                }

                if (group != null)
                {
                    if (group.Type == GroupType.Group && group.Count > 1)
                    {
                        await newMapInstance.SendPacketAsync(group.GeneratePidx(character));
                    }
                }

                // A player leaving destroys their entity on the map's executor, so the others are read there.
                var others = await newMapInstance.Executor.RunAsync(() => Task.FromResult(sessionRegistry
                    .GetSessions(s => s.HasPlayerEntity && s != session && s.Character.MapInstanceId == mapInstanceId)
                    .SelectMany(s => DescribeTo(s.Character))
                    .ToList()));
                await session.SendPacketsAsync(others);

                IEnumerable<IPacket> DescribeTo(PlayerComponentBundle otherCharacter)
                {
                    var prefix = otherCharacter.Authority == AuthorityType.Moderator
                        ? $"[{gameLanguageLocalizer[LanguageKey.SUPPORT, otherCharacter.AccountLanguage]}]"
                        : string.Empty;
                    yield return otherCharacter.GenerateIn(prefix);
                    yield return otherCharacter.GenerateGidx();

                    if (!otherCharacter.Invisible)
                    {
                        foreach (var effect in otherCharacter.GenerateLastingEffects(arrivedAt))
                        {
                            yield return effect;
                        }

                        foreach (var shadow in otherCharacter.GenerateShadows(arrivedAt))
                        {
                            yield return shadow;
                        }

                        foreach (var mate in otherCharacter.Mates.Values)
                        {
                            if (mate.Entity is { } entity)
                            {
                                yield return entity.GenerateIn(
                                    mate.SpecialistSkills(otherCharacter.Inventory, partnerSkillCatalog));
                            }
                        }
                    }

                    if (otherCharacter.Shop != null)
                    {
                        yield return otherCharacter.GeneratePFlag();
                        yield return otherCharacter.GenerateShop(session.Account.Language);
                    }
                }

                await newMapInstance.SendPacketAsync(titInfoPacket);
                newMapInstance.IsSleeping = false;

                // On the map's executor no tick can respawn or move anything between the snapshot and
                // the registration, so what the player is not shown here reaches them as a broadcast.
                await newMapInstance.Executor.RunAsync(async () =>
                {
                    if (channelId != null)
                    {
                        newMapInstance.Sessions.Add(session.ConnectedChannel);
                    }

                    await session.SendPacketsAsync(newMapInstance.GetMapItems(accountLanguage));
                });

                if (channelId != null)
                {
                    // A hidden player still arrives, flagged so the others do not draw them until they are revealed.
                    var prefix = authority == AuthorityType.Moderator
                        ? $"[{gameLanguageLocalizer[LanguageKey.SUPPORT, accountLanguage]}]"
                        : string.Empty;
                    await newMapInstance.SendPacketAsync(character.GenerateIn(prefix), new EveryoneBut(channelId));
                    if (!invisible)
                    {
                        await newMapInstance.SendPacketAsync(character.GenerateGidx(), new EveryoneBut(channelId));
                        foreach (var effect in character.GenerateLastingEffects(arrivedAt))
                        {
                            await newMapInstance.SendPacketAsync(effect, new EveryoneBut(channelId));
                        }

                        foreach (var shadow in character.GenerateShadows(arrivedAt))
                        {
                            await newMapInstance.SendPacketAsync(shadow, new EveryoneBut(channelId));
                        }
                    }
                }

                foreach (var (mate, x, y) in placement)
                {
                    if (!wasOnMap)
                    {
                        await session.SendPacketAsync(new CtlPacket
                        {
                            Type = VisualType.Npc, PetId = mate.MateTransportId, Action = 3, Unknown = 0
                        });
                    }

                    if (mate.Entity is { } entity && entity.World == newMapInstance.EcsWorld)
                    {
                        await mate.AnnounceAsync(character, newMapInstance, partnerSkillCatalog);
                        continue;
                    }

                    await mate.SpawnAsync(character, newMapInstance, x, y, partnerSkillCatalog);
                }

                if (minilandProvider.GetMinilandFromMapInstanceId(mapInstanceId)?.OwnerId == characterId)
                {
                    foreach (var mate in character.Mates.Values.Where(s => !s.IsTeamMember))
                    {
                        var (x, y) = MatePlacement.MinilandSpot(mate, newMapInstance.Map, random);
                        await mate.SpawnAsync(character, newMapInstance, x, y, partnerSkillCatalog);
                    }
                }

                // On entering the game the panel is rebuilt after its p_clear by the world entry steps.
                if (wasOnMap)
                {
                    await session.SendPacketAsync(character.GeneratePinit());
                }

                await session.SendPacketsAsync(character.GenerateLastingEffects(arrivedAt));
                await session.SendPacketsAsync(character.GenerateShadows(arrivedAt));
                if (group is { IsEmpty: false })
                {
                    await session.SendPacketsAsync(group.GeneratePst());
                }

                await session.SendPacketsAsync(teamMates.Select(s => s.GenerateCond()));
                await session.SendPacketsAsync(teamMates.Select(s => s.GeneratePst()));
                await session.SendPacketsAsync(character.GenerateTimedItemReminders(clock.GetCurrentInstant()));

                await gameEvents.RaiseAsync(new Messaging.Events.MapInstanceEnteredEvent(session, newMapInstance, currentMapInstance));
                await gameEvents.RaiseAsync(new MovementConditionChangedEvent(character));
            }
            finally
            {
                if (session.HasPlayerEntity)
                {
                    session.Character.IsChangingMapInstance = false;
                }
            }
        }

        // Moves the player's entity, and those of the mates placed beside them, into the other map's world,
        // with nothing shown or announced.
        public static bool MovePlayer(ClientSession session, MapInstance from, MapInstance to, int? mapX, int? mapY,
            IReadOnlyList<(Mate Mate, short X, short Y)>? mates = null)
        {
            var moved = false;
            MapWorld.Exclusive(from.EcsWorld, to.EcsWorld, () =>
            {
                if (!session.HasPlayerEntity)
                {
                    return;
                }

                var oldWorld = session.Character.World;
                var oldEntity = session.Character.Entity;
                if (oldWorld != from.EcsWorld)
                {
                    return;
                }

                var playerEntity = session.Character.CopyTo(to.EcsWorld);
                to.EcsWorld.Exclusive(world =>
                {
                    ref var position = ref world.Get<PositionComponent>(playerEntity);
                    position = position with
                    {
                        MapInstanceId = to.MapInstanceId,
                        PositionX = mapX != null ? (short)mapX : position.PositionX,
                        PositionY = mapY != null ? (short)mapY : position.PositionY,
                        Direction = Facing.South
                    };
                    ref var visual = ref world.Get<VisualComponent>(playerEntity);
                    visual = visual with { IsSitting = false };
                    ref var context = ref world.Get<PlayerContextComponent>(playerEntity);
                    context = context with { MapInstance = to };
                });

                var location = session.Character.Location;
                location.MoveTo(to.EcsWorld, playerEntity);
                session.SetPlayerEntity(playerEntity, to.EcsWorld);
                oldWorld.Forward(oldEntity, location);
                oldWorld.DestroyEntity(oldEntity);

                foreach (var (mate, x, y) in mates ?? [])
                {
                    if (mate.Entity is { } bundle && bundle.World == from.EcsWorld)
                    {
                        MoveMate(bundle, from, to, x, y);
                    }
                }

                moved = true;
            });
            return moved;
        }

        private static void MoveMate(MateComponentBundle mate, MapInstance from, MapInstance to, short x, short y)
        {
            var (oldEntity, _) = mate.At;
            if (!from.EcsWorld.IsAlive(oldEntity))
            {
                return;
            }

            var mateEntity = mate.CopyTo(to.EcsWorld);
            var location = to.EcsWorld.Exclusive(world =>
            {
                ref var position = ref world.Get<PositionComponent>(mateEntity);
                position = position with { MapInstanceId = to.MapInstanceId, PositionX = x, PositionY = y, Direction = Facing.South };
                ref var state = ref world.Get<NpcStateComponent>(mateEntity);
                state = state with { MapInstance = to };
                return world.Get<EntityLocationComponent>(mateEntity).Location;
            });

            location.MoveTo(to.EcsWorld, mateEntity);
            from.EcsWorld.Forward(oldEntity, location);
            from.EcsWorld.DestroyEntity(oldEntity);
        }

        public async Task ChangeMapByCharacterIdAsync(long characterId, short mapId, short mapX, short mapY)
        {
            var sender = sessionRegistry.GetSenderByCharacterId(characterId);
            if (sender is ClientSession session)
            {
                await ChangeMapAsync(session, mapId, mapX, mapY);
            }
        }
    }
}
