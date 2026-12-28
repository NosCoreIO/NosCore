
using Arch.Core;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.GroupService;
using NodaTime;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MovementService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.MapChangeService.Arrival;

namespace NosCore.GameObject.Services.MapChangeService
{
    public class MapChangeService(IMapInstanceAccessorService mapInstanceAccessorService, IClock clock,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage, ILogger<MapChangeService> logger,
            IGameEventDispatcher gameEvents,
            ScriptedInstanceService.IScriptedInstanceService scriptedInstanceService,
            ChannelService.IChannelService channelService, ExchangeService.IExchangeService exchangeService,
            IEnumerable<IMapArrivalStep> arrivalSteps, IMateRevivalService mateRevivalService)
        : IMapChangeService
    {
        private readonly IMapArrivalStep[] _arrivalSteps = arrivalSteps.OrderBy(s => s.Order).ToArray();

        public Task ChangeMapAsync(ClientSession session, short? mapId = null, short? mapX = null, short? mapY = null) =>
            ChangeMapCoreAsync(session, mapId, mapX, mapY);

        public Task<bool> TryChangeMapAsync(ClientSession session, short mapId, short mapX, short mapY)
        {
            // A detached move could still happen after the caller had given the fare back.
            if (session.IsClosing || (MapExecutor.IsInsideAny && (!MapExecutor.CanStepAway || !session.PacketLock.IsHeld)))
            {
                return Task.FromResult(false);
            }

            return ChangeMapCoreAsync(session, mapId, mapX, mapY);
        }

        private async Task<bool> ChangeMapCoreAsync(ClientSession session, short? mapId, short? mapX, short? mapY)
        {
            if (!session.HasPlayerEntity)
            {
                return false;
            }

            var mapInstance = mapId != null
                ? mapInstanceAccessorService.GetBaseMapById((short)mapId)
                : session.Character.MapInstance;
            if (mapInstance == null)
            {
                logger.LogError(
                    logLanguage[LogLanguageKey.MAP_DONT_EXIST], mapId);
                return false;
            }

            if (await channelService.TryMoveToHostAsync(session, mapInstance,
                    mapX ?? session.Character.MapX, mapY ?? session.Character.MapY))
            {
                return true;
            }

            return !session.IsClosing && await ChangeMapInstanceAsync(session, mapInstance.MapInstanceId, mapX, mapY, null);
        }

        public Task ChangeMapAsync(ClientSession session, short mapId, short mapX, short mapY, IPacket arrivalNotice) =>
            SendAwayAsync(session, session.Character.MapInstanceId, () => ChangeMapAsync(session, mapId, mapX, mapY), arrivalNotice);

        // Whoever has left the map by their turn stays where they are.
        private async Task SendAwayAsync(ClientSession session, Guid from, Func<Task> move, IPacket? notice)
        {
            if (MapExecutor.IsInsideAny)
            {
                RunDetached(() => SendAwayAsync(session, from, move, notice));
                return;
            }

            using (await session.PacketLock.AcquireUnlessHeldAsync())
            {
                if (!session.PlayerIs(player => player.MapInstanceId == from))
                {
                    return;
                }

                await move();
                if (notice != null)
                {
                    await session.SendPacketAsync(notice);
                }
            }
        }

        public Task ChangeMapInstanceAsync(ClientSession session, Guid mapInstanceId, int? mapX = null, int? mapY = null) =>
            ChangeMapInstanceAsync(session, mapInstanceId, mapX, mapY, null);

        public Task ChangeMapInstanceFromAsync(ClientSession session, Guid from, Guid to, int mapX, int mapY) =>
            SendAwayAsync(session, from, () => ChangeMapInstanceAsync(session, to, mapX, mapY), null);

        public Task EnterInstanceAsync(ClientSession session, Guid mapInstanceId, int mapX, int mapY, HomeCell comesBackTo) =>
            ChangeMapInstanceAsync(session, mapInstanceId, mapX, mapY, comesBackTo);

        public Task VisitAsync(ClientSession session, Guid mapInstanceId, int mapX, int mapY) =>
            ChangeMapInstanceAsync(session, mapInstanceId, mapX, mapY, null, isVisit: true);

        private async Task<bool> ChangeMapInstanceAsync(ClientSession session, Guid mapInstanceId, int? mapX, int? mapY, HomeCell? comesBackTo, bool isVisit = false)
        {
            // A packet handler moving its own player gives its map back for the move and carries
            // on on the new map. Other work running on a map, including a handler moving someone
            // else, must not wait for a session; the change runs in the background and takes that
            // player's packet lock there.
            if (MapExecutor.IsInsideAny)
            {
                if (MapExecutor.CanStepAway && session.PacketLock.IsHeld)
                {
                    return await MapExecutor.StepAwayAsync(() => ChangeMapInstanceAsync(session, mapInstanceId, mapX, mapY, comesBackTo, isVisit),
                        () => session.HasPlayerEntity ? session.Character.MapInstance?.Executor : null);
                }

                RunDetached(() => ChangeMapInstanceAsync(session, mapInstanceId, mapX, mapY, comesBackTo, isVisit));
                return false;
            }

            using (await session.PacketLock.AcquireUnlessHeldAsync())
            {
                var destination = mapInstanceAccessorService.GetMapInstance(mapInstanceId);
                using var held = destination?.Door.TryHold();
                if (!session.Player.TryBeginMapChange())
                {
                    return false;
                }

                try
                {
                    return await ChangeMapInstanceClaimedAsync(session, mapInstanceId, held == null ? null : destination, mapX, mapY, comesBackTo, isVisit);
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

        private async Task<bool> ChangeMapInstanceClaimedAsync(ClientSession session, Guid mapInstanceId, MapInstance? newMapInstance,
            int? mapX, int? mapY, HomeCell? comesBackTo, bool isVisit)
        {
            if (!session.HasPlayerEntity)
            {
                return false;
            }

            var character = session.Character;
            if (character.MapInstance == null)
            {
                return false;
            }

            character.IsChangingMapInstance = true;
            try
            {
                if (newMapInstance == null || newMapInstance.Executor.IsClosed)
                {
                    logger.LogError(logLanguage[LogLanguageKey.MAP_DONT_EXIST], newMapInstance?.Map.MapId.ToString() ?? mapInstanceId.ToString());
                    return false;
                }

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

                // A warehouse only stays usable on the map where it was opened.
                character.CloseWarehouses();

                // On entering the game the player is not on a map yet, so there is nothing to leave.
                var wasOnMap = session.Channel?.Id != null && currentMapInstance.RemoveSession(session.Channel);
                var gone = new List<IPacket>();
                if (wasOnMap)
                {
                    await session.SendPacketAsync(currentMapInstance.GenerateCMap(false));
                    gone.Add(character.GenerateOut());
                }

                await mateRevivalService.GetUpAtHomeAsync(character, newMapInstance);

                // The team walks over with its owner, keeping its buffs and cooldowns; the others stay behind.
                var teamMates = character.Mates.Values.Where(s => s.State == MateState.WithOwner).ToList();
                var placement = MatePlacement.Arrange(mapX != null ? (short)mapX : character.PositionX,
                    mapY != null ? (short)mapY : character.PositionY, newMapInstance.Map,
                    character.KeepsTeamAwayFrom(newMapInstance) ? [] : teamMates);
                foreach (var mate in character.Mates.Values)
                {
                    if (placement.Any(p => p.Mate == mate) && mate.Entity is { } entity && entity.World == currentMapInstance.EcsWorld)
                    {
                        gone.Add(entity.GenerateOut());
                        continue;
                    }

                    await (mate.State == MateState.WithOwner
                        ? mate.WaitAwayAsync(currentMapInstance)
                        : mate.DespawnAsync(currentMapInstance));
                }

                var leftRun = scriptedInstanceService.GetRun(currentMapInstance.MapInstanceId);
                var enteredRun = scriptedInstanceService.GetRun(mapInstanceId);
                var hasVisited = leftRun != null && character.VisitedRun == leftRun;
                // Written before the move, so the run never counts a visitor, not even for a moment.
                character.VisitedRun = enteredRun == leftRun
                    ? hasVisited ? leftRun : null
                    : isVisit && character.Group.RaidRun != enteredRun ? enteredRun : null;

                // Holding both maps keeps their own work away from the player while they move;
                // holding both worlds keeps everything else away for the copy itself.
                var leaving = currentMapInstance.Executor.IsClosed ? newMapInstance.Executor : currentMapInstance.Executor;
                var moved = false;
                await MapExecutor.RunExclusiveAsync(leaving, newMapInstance.Executor, async () =>
                {
                    // Together with the move, or someone arriving in between is shown a player who has gone.
                    await currentMapInstance.SendPacketsAsync(gone);
                    moved = MovePlayer(session, currentMapInstance, newMapInstance, mapX, mapY, placement, comesBackTo);
                });
                if (!moved)
                {
                    return false;
                }

                if (wasOnMap)
                {
                    await session.SendPacketAsync(new MapOutPacket());
                }

                character = session.Character;

                if (leftRun != null && enteredRun != leftRun
                    && !await scriptedInstanceService.DisposeIfEmptyAsync(leftRun) && !hasVisited)
                {
                    leftRun.PlayerLeft(character.CharacterId);
                }

                // Under the membership lock, so a kick or disband running meanwhile cannot have the player
                // rejoin a team that has just dropped them.
                using (await Group.MembershipLock.AcquireAsync())
                {
                    character.Group.Rejoin(character);
                }

                var arrival = new MapArrival(session, character, currentMapInstance, newMapInstance, wasOnMap, placement, teamMates,
                    character.Group, character.GenerateTitInfo(), clock.GetCurrentInstant());
                foreach (var step in _arrivalSteps.Where(s => s.Order < 0))
                {
                    await step.SendAsync(arrival);
                }

                await RegisterAsync(arrival);
                foreach (var step in _arrivalSteps.Where(s => s.Order >= 0))
                {
                    await step.SendAsync(arrival);
                }

                await gameEvents.RaiseAsync(new Messaging.Events.MapInstanceEnteredEvent(session, newMapInstance, currentMapInstance));
                await gameEvents.RaiseAsync(new MovementConditionChangedEvent(character));
                return true;
            }
            finally
            {
                if (session.HasPlayerEntity)
                {
                    session.Character.IsChangingMapInstance = false;
                }
            }
        }

        // On the map's executor no tick can respawn or move anything between what the arriving player was shown
        // and the registration, so what they were not shown reaches them as a broadcast.
        private static async Task RegisterAsync(MapArrival arrival)
        {
            var (session, character, newMapInstance) = (arrival.Session, arrival.Character, arrival.To);
            var channelId = character.Channel?.Id;
            await newMapInstance.SendPacketAsync(arrival.TitInfo);
            newMapInstance.IsSleeping = false;

            await newMapInstance.Executor.RunAsync(async () =>
            {
                if (channelId != null)
                {
                    newMapInstance.Sessions.Add(session.ConnectedChannel);
                }

                await session.SendPacketsAsync(newMapInstance.GetMapItems(character.AccountLanguage));
            });

            if (channelId == null)
            {
                return;
            }

            await newMapInstance.SendPacketsAsync(character.Look.Introduce(arrival.ArrivedAt, arrival.WasOnMap), new EveryoneBut(channelId));
        }

        // Moves the player's entity, and those of the mates placed beside them, into the other map's world,
        // with nothing shown or announced. Leaving the open world is the one moment the way home is written.
        public static bool MovePlayer(ClientSession session, MapInstance from, MapInstance to, int? mapX, int? mapY,
            IReadOnlyList<(Mate Mate, short X, short Y)>? mates = null, HomeCell? comesBackTo = null)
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
                    if (from.Kind.IsOpenWorld && !to.Kind.IsOpenWorld)
                    {
                        ref var way = ref world.Get<WayHomeComponent>(playerEntity);
                        way = way with { EnteredFrom = comesBackTo ?? new HomeCell(from.Map.MapId, position.PositionX, position.PositionY) };
                    }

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
                        MoveMate(bundle, playerEntity, from, to, x, y);
                    }
                }

                moved = true;
            });
            return moved;
        }

        private static void MoveMate(MateComponentBundle mate, Entity owner, MapInstance from, MapInstance to, short x, short y)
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
                ref var visual = ref world.Get<VisualComponent>(mateEntity);
                visual = visual with { IsSitting = false };
                ref var mateState = ref world.Get<MateStateComponent>(mateEntity);
                mateState = mateState with { OwnerHandle = owner };
                // The blow it was winding up stays on the map it left.
                ref var cooldowns = ref world.Get<SkillCooldownComponent>(mateEntity);
                cooldowns = cooldowns with { CastingUntil = Instant.MinValue };
                return world.Get<EntityLocationComponent>(mateEntity).Location;
            });

            location.MoveTo(to.EcsWorld, mateEntity);
            from.EcsWorld.Forward(oldEntity, location);
            from.EcsWorld.DestroyEntity(oldEntity);
        }
    }
}
