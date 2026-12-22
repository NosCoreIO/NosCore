//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Core.Observability;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Networking;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NodaTime;
using NosCore.GameObject.Ecs.Components;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.LandOfDeathService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

// Client-driven revive branch after the death dlgi. Three flavours:
//   Type 0 — "continue here": free at lvl<=20; lvl>20 costs 10x Seed of Power
//            and only restores HP/MP to 50%. Not enough seeds =>
//            fall through to the save-point branch with an info message.
//   Type 1 — "save point": warp to the respawn stored by IRespawnService,
//            full HP/MP restore.
//   Type 2 — "arena" (PVP respawn): −100 gold, full HP/MP, same map, and the arena revival card
//            ("Invincible in PvP"). Only offered inside an arena.
//
// In the Land of Death, type 0 spends a Saver for a full revive on the spot and type 1 goes back
// to the entrance, which is also where a player without a Saver ends up.
//
// Every branch ends with `tp` (position) + `revive` + refreshed `stat`.
public sealed class PlayerRevivalService(IInventoryService inventoryService,
    IRespawnService respawnService,
    IMapChangeService mapChangeService,
    IMateRevivalService mateRevivalService,
    ILowLevelBuffService lowLevelBuffService,
    ISessionRegistry sessionRegistry,
    IBuffService buffService,
    ICardCatalog cardCatalog,
    IItemCatalog itemCatalog,
    ILandOfDeathService landOfDeathService,
    IScriptedInstanceService scriptedInstanceService,
    IClock clock,
    TimeProvider time,
    ILogger<PlayerRevivalService> logger,
    ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IPlayerRevivalService
{
    public static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan InstantCombatNoticeDelay = TimeSpan.FromMilliseconds(2300);
    public static readonly TimeSpan InstantCombatReturnDelay = TimeSpan.FromMilliseconds(300);
    private const short SeedsRequired = 10;
    private const long ArenaReviveCost = 100;

    public async Task AnswerAsync(ClientSession session, RevivalType type)
    {
        if (!session.HasPlayerEntity) return;
        var character = session.Character;
        // Only the dead can be revived: a living player must not spend a Saver to heal or ask to be sent back.
        if (character.IsAlive || character.IsReviving) return;
        // A scripted run brings back its own players, from the answer to the dialog it asked. The Land of
        // Death is a scripted run too, but its revival (a Saver on the spot or back to the entrance) is below.
        if (character.MapInstance is { } map && map.MapInstanceType != MapInstanceType.LodInstance
            && scriptedInstanceService.GetRun(map.MapInstanceId) is { } run)
        {
            await run.RevivalAnsweredAsync(character);
            return;
        }

        // The player stays dead, so nothing can target them, until a branch below restores them where
        // they will stand.
        character.IsReviving = true;
        var protect = false;
        try
        {
            var inLandOfDeath = character.MapInstance?.MapInstanceType == MapInstanceType.LodInstance;
            switch (type)
            {
                case RevivalType.InPlace when inLandOfDeath:
                    ClaimPendingRevive(character);
                    await ReviveWithSaverAsync(session);
                    break;
                case RevivalType.AtSavePoint when inLandOfDeath:
                    ClaimPendingRevive(character);
                    await landOfDeathService.ReturnToEntranceAsync(session);
                    break;
                case RevivalType.InPlace when character.MapInstance?.MapInstanceType != MapInstanceType.ArenaInstance:
                    ClaimPendingRevive(character);
                    await ReviveInPlaceAsync(session);
                    break;
                case RevivalType.AtSavePoint:
                    ClaimPendingRevive(character);
                    await ReviveAtSavePointAsync(session);
                    break;
                case RevivalType.InArena when character.MapInstance?.MapInstanceType == MapInstanceType.ArenaInstance:
                    protect = await ReviveInArenaAsync(session);
                    break;
                default:
                    return;
            }
        }
        catch
        {
            character.IsAlive = false;
            throw;
        }
        finally
        {
            character.IsReviving = false;
        }

        // Outside the try above: the client has already been told the fighter is back, so a failure
        // here must not undo that.
        if (protect)
        {
            await ApplyArenaProtectionAsync(character);
        }
    }

    // A revive timeout acts only while the ask it made is still pending; answering it before the first
    // await keeps that timeout from also sending the player away.
    private static void ClaimPendingRevive(PlayerComponentBundle character) => character.ReviveAskedAt = default;

    private async Task ReviveInPlaceAsync(ClientSession session)
    {
        var character = session.Character;
        var percent = 100;

        if (character.Level > 20)
        {
            var seedOfPower = itemCatalog.GetMaterialVNum(MaterialType.SeedOfPower);
            if (character.Inventory.CountItem(seedOfPower) < SeedsRequired)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSeedOfPower));
                await ReviveAtSavePointAsync(session,
                    character.GenerateSayi(SayColorType.Default, Game18NConstString.NotEnoughPowerSeed));
                return;
            }

            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.YouHaveUsed, 2,
                seedOfPower, SeedsRequired));
            await session.SendPacketsAsync(
                inventoryService.RemoveItemAmountByVNum(character, seedOfPower, SeedsRequired));
            percent = 50;
        }

        await ReviveHereAsync(session, percent);
    }

    private async Task ReviveWithSaverAsync(ClientSession session)
    {
        var character = session.Character;
        var saver = itemCatalog.GetMaterialVNum(MaterialType.Saver);
        if (character.Inventory.CountItem(saver) < 1)
        {
            await landOfDeathService.ReturnToEntranceAsync(session);
            return;
        }

        await session.SendPacketsAsync(inventoryService.RemoveItemAmountByVNum(character, saver, 1));
        await ReviveHereAsync(session, 100);
    }

    // False when the fighter could not pay and went back to the save point instead.
    private async Task<bool> ReviveInArenaAsync(ClientSession session)
    {
        var character = session.Character;
        if (character.Gold < ArenaReviveCost)
        {
            await ReviveAtSavePointAsync(session);
            return false;
        }

        await character.SpendGoldAsync(ArenaReviveCost);
        await ReviveHereAsync(session, 100);
        return true;
    }

    private async Task ApplyArenaProtectionAsync(PlayerComponentBundle character)
    {
        var protection = cardCatalog.GetTriggeredCard(CardTrigger.ArenaRevival);
        if (protection == null)
        {
            logger.LogWarning(logLanguage[LogLanguageKey.ARENA_REVIVAL_CARD_MISSING]);
            return;
        }

        await buffService.ApplyAsync(character, protection, cardCatalog.GetCardBCards(protection.CardId), character);
    }

    public async Task ReviveHereAsync(ClientSession session, int percent)
    {
        var character = session.Character;
        RestoreLife(character, percent);
        await BroadcastReviveAsync(session, character.PositionX, character.PositionY, inPlace: true);
    }

    public Task ReviveAtSavePointAsync(ClientSession session) => ReviveAtSavePointAsync(session, null);

    private async Task ReviveAtSavePointAsync(ClientSession session, IPacket? onArrival)
    {
        var character = session.Character;
        var respawnMapTypeId = respawnService.ResolveRevivalMapTypeId(character);
        var (mapId, x, y) = respawnService.GetRespawnLocation(character, respawnMapTypeId);

        // The save point gives a single point of HP and MP back, and the player only counts as alive once
        // they have left the map they died on.
        RestoreLife(character, 0, alive: false);
        await mapChangeService.ChangeMapAsync(session, mapId, x, y);
        if (onArrival != null)
        {
            await session.SendPacketAsync(onArrival);
        }

        character.IsAlive = true;
        await BroadcastReviveAsync(session, x, y, inPlace: false);
    }

    public void ReviveAtSavePointUnlessAnswered(PlayerComponentBundle player)
    {
        var mapInstanceId = player.MapInstance?.MapInstanceId;
        var askedAt = clock.GetCurrentInstant();
        player.ReviveAskedAt = askedAt;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(AnswerTimeout, time);
                if (player.ReviveAskedAt != askedAt || player.IsAlive || player.IsReviving
                    || player.MapInstance?.MapInstanceId != mapInstanceId
                    || sessionRegistry.GetSessionByCharacterId(player.CharacterId) is not { } session)
                {
                    return;
                }

                player.ReviveAskedAt = default;
                player.IsReviving = true;
                try
                {
                    await ReviveAtSavePointAsync(session);
                }
                finally
                {
                    player.IsReviving = false;
                }
            }
            catch (Exception e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.REVIVE_TIMEOUT_FAILED], player.CharacterId);
                NosCoreMetrics.RecordFailure(FailureBoundary.ReviveTimeout);
            }
        });
    }

    public void ReturnFromInstantCombatSoon(PlayerComponentBundle player)
    {
        var mapInstanceId = player.MapInstance?.MapInstanceId;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(InstantCombatNoticeDelay, time);
                if (!StillDownIn(mapInstanceId, out var session))
                {
                    return;
                }

                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ReturningToVillageDiedDuringQuickMission));
                // The notice needs a moment on screen: the client clears it when the map changes.
                await Task.Delay(InstantCombatReturnDelay, time);
                if (!StillDownIn(mapInstanceId, out session))
                {
                    return;
                }

                await session.SendPacketAsync(new EventPacket { Type = EventPacketType.ClearTimeSpaceUI });
                await player.ReviveAsync(fully: false);
                await mapChangeService.ChangeMapAsync(session, player.MapId, player.MapX, player.MapY);
            }
            catch (Exception e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.INSTANT_COMBAT_RETURN_FAILED], player.CharacterId);
                NosCoreMetrics.RecordFailure(FailureBoundary.ReviveTimeout);
            }
        });

        bool StillDownIn(Guid? mapInstanceId, [NotNullWhen(true)] out ClientSession? session)
        {
            session = null;
            return !player.IsAlive && player.MapInstance?.MapInstanceId == mapInstanceId
                && (session = sessionRegistry.GetSessionByCharacterId(player.CharacterId)) != null;
        }
    }

    private static void RestoreLife(PlayerComponentBundle character, int percent, bool alive = true)
    {
        character.Mp = Math.Max(1, character.MaxMp * percent / 100);
        character.Update((ref HealthComponent health) =>
        {
            health.Hp = Math.Max(1, health.MaxHp * percent / 100);
            health.IsAlive = alive;
        });
    }

    private async Task BroadcastReviveAsync(ClientSession session, short x, short y, bool inPlace)
    {
        var character = session.Character;
        var mapInstance = character.MapInstance;
        if (mapInstance == null) return;

        // A map change has already brought the team along.
        if (inPlace)
        {
            await mateRevivalService.RejoinOwnerAsync(character, x, y);
        }

        await character.TeleportAsync(x, y);

        await mapInstance.SendPacketAsync(character.GenerateRevive());

        await session.SendPacketAsync(character.GeneratePinit());
        await session.SendPacketAsync(character.GenerateStat());
        await lowLevelBuffService.RefreshAsync(character);
    }
}
