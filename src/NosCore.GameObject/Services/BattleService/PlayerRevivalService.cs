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
using NosCore.Algorithm.LevelRequirementService;
using NosCore.Core.Observability;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Networking;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NodaTime;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.LandOfDeathService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.ServicePriceService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

// Client-driven revive branch after the death dlgi. Three flavours:
//   Type 0 — "continue here": free at low level; then it costs Seeds of Power
//            and only restores HP/MP to 50%. Not enough seeds =>
//            fall through to the save-point branch with an info message.
//   Type 1 — "save point": warp to the respawn stored by IRespawnService,
//            full HP/MP restore.
//   Type 2 — "arena" (PVP respawn): costs gold, full HP/MP, same map, and the arena revival card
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
    ISessionRegistry sessionRegistry,
    IBuffService buffService,
    ICardCatalog cardCatalog,
    IItemCatalog itemCatalog,
    INpcMonsterCatalog npcMonsters,
    IServicePriceCatalog prices,
    ILandOfDeathService landOfDeathService,
    ILevelRequirementService levelRequirementService,
    IScriptedInstanceService scriptedInstanceService,
    IClock clock,
    TimeProvider time,
    ILogger<PlayerRevivalService> logger,
    ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IPlayerRevivalService
{
    public static readonly TimeSpan QuestionDelay = TimeSpan.FromMilliseconds(2900);

    // Counted from the fall.
    public static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan InstantCombatNoticeDelay = TimeSpan.FromMilliseconds(2300);
    public static readonly TimeSpan InstantCombatReturnDelay = TimeSpan.FromMilliseconds(300);

    // Measured on packet traces without times, so both are close rather than exact.
    public static readonly TimeSpan SealDelay = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan SealTime = TimeSpan.FromSeconds(15);
    private const int SealEffect = 4802;
    private const int SealedVitalsPercent = 50;

    public async Task AnswerAsync(ClientSession session, RevivalType type)
    {
        if (!session.HasPlayerEntity) return;
        var character = session.Character;
        // Only the dead can be revived: a living player must not spend a Saver to heal or ask to be sent back.
        if (character.Life is LifeState.Alive or LifeState.Reviving) return;
        // A scripted run brings back its own players, from the answer to the dialog it asked. The Land of
        // Death is a scripted run too, but its revival (a Saver on the spot or back to the entrance) is below.
        if (character.MapInstance is { } map && map.MapInstanceType != MapInstanceType.LodInstance
            && scriptedInstanceService.GetRun(map.MapInstanceId) is { Host.RevivesItsPlayers: true } run && !run.IsVisitedBy(character))
        {
            await run.RevivalAnsweredAsync(character, type);
            return;
        }

        if (!IsOffered(type, character) || !character.TryStartReviving()) return;
        await ReviveAsync(session, type);
    }

    // An arena sells its revive on the spot; everywhere else has its own.
    private static bool IsOffered(RevivalType type, PlayerComponentBundle character) => type switch
    {
        RevivalType.InPlace => character.MapInstance?.MapInstanceType != MapInstanceType.ArenaInstance,
        RevivalType.InArena => character.MapInstance?.MapInstanceType == MapInstanceType.ArenaInstance,
        _ => type == RevivalType.AtSavePoint,
    };

    private async Task ReviveAsync(ClientSession session, RevivalType type)
    {
        if (!session.TryGetCharacter(out var character)) return;
        var inLandOfDeath = character is { VisitedRun: null, MapInstance.MapInstanceType: MapInstanceType.LodInstance };
        try
        {
            await (type switch
            {
                RevivalType.InPlace when inLandOfDeath => ReviveWithSaverAsync(session),
                RevivalType.InPlace => ReviveInPlaceAsync(session),
                RevivalType.InArena => ReviveInArenaAsync(session),
                _ when inLandOfDeath => landOfDeathService.ReturnToEntranceAsync(session),
                _ => ReviveAtSavePointAsync(session),
            });
        }
        catch when (character.HasLeft)
        {
            // Logging out has already saved them where they fell.
        }
        catch
        {
            character.FailToRevive();
            throw;
        }
    }

    private async Task ReviveInPlaceAsync(ClientSession session)
    {
        var character = session.Character;
        var percent = 100;

        if (!levelRequirementService.RevivesForFree(character.Level))
        {
            var seedOfPower = itemCatalog.GetMaterialVNum(MaterialType.SeedOfPower);
            if (prices.Find(ServicePriceType.Revival) is not { } price
                || character.Inventory.CountItem(seedOfPower) < price.SeedsOfPower)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSeedOfPower));
                await ReviveAtSavePointAsync(session,
                    character.GenerateSayi(SayColorType.Default, Game18NConstString.NotEnoughPowerSeed));
                return;
            }

            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.YouHaveUsed, 2,
                seedOfPower, price.SeedsOfPower));
            await session.SendPacketsAsync(
                inventoryService.RemoveItemAmountByVNum(character, seedOfPower, price.SeedsOfPower));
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

    private async Task ReviveInArenaAsync(ClientSession session)
    {
        var character = session.Character;
        if (prices.Find(ServicePriceType.ArenaRevival) is not { } price || character.Gold < price.Gold)
        {
            await ReviveAtSavePointAsync(session);
            return;
        }

        await character.SpendGoldAsync(price.Gold);
        await ReviveHereAsync(session, 100);
        await ApplyArenaProtectionAsync(character);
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
        character.StandUp(Math.Max(1, character.MaxHp * percent / 100), Math.Max(1, character.MaxMp * percent / 100));
        await BroadcastReviveAsync(session, character.PositionX, character.PositionY, inPlace: true);
    }

    public Task ReviveAtSavePointAsync(ClientSession session) => ReviveAtSavePointAsync(session, null);

    private async Task ReviveAtSavePointAsync(ClientSession session, IPacket? onArrival)
    {
        // The save point gives a single point of HP and MP back.
        session.Character.SetVitals(1, 1);
        await StandUpAtSavePointAsync(session, onArrival);
    }

    private async Task StandUpAtSavePointAsync(ClientSession session, IPacket? onArrival)
    {
        var character = session.Character;
        var respawnMapTypeId = respawnService.ResolveRevivalMapTypeId(character);
        var (mapId, x, y) = respawnService.GetRespawnLocation(character, respawnMapTypeId);

        // The player only counts as alive once they have left the map they died on.
        await mapChangeService.ChangeMapAsync(session, mapId, x, y);
        if (onArrival != null)
        {
            await session.SendPacketAsync(onArrival);
        }

        character.StandUp();
        await BroadcastReviveAsync(session, x, y, inPlace: false);
    }

    public void AskHowToRevive(PlayerComponentBundle player, DlgiPacket question)
    {
        var mapInstanceId = player.MapInstance?.MapInstanceId;
        var askedAt = clock.GetCurrentInstant();
        if (!player.TryAskToRevive(askedAt)) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(QuestionDelay, time);
                if (SessionStillOn(player, mapInstanceId) is not { } session
                    || !await player.OnMapAsync(() => Task.FromResult(player.AwaitsAnswerTo(askedAt))))
                {
                    return;
                }

                await session.SendPacketAsync(question);
                await Task.Delay(AnswerTimeout - QuestionDelay, time);
                session = SessionStillOn(player, mapInstanceId);
                if (session == null || !await player.OnMapAsync(() => Task.FromResult(player.TryTimeOut(askedAt))))
                {
                    return;
                }

                await ReviveAsync(session, RevivalType.AtSavePoint);
            }
            catch (Exception e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.REVIVE_TIMEOUT_FAILED], player.CharacterId);
                NosCoreMetrics.RecordFailure(FailureBoundary.ReviveTimeout);
            }
        });
    }

    public void SealUntilReturn(PlayerComponentBundle player)
    {
        var mapInstanceId = player.MapInstance?.MapInstanceId;
        var fellAt = clock.GetCurrentInstant();
        if (!player.TryAwaitSeal(fellAt)) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(SealDelay, time);
                var morph = npcMonsters.GetNpcMonster(MonsterRole.GlacernonSeal)?.NpcMonsterVNum ?? 0;
                if (SessionStillOn(player, mapInstanceId) is not { } session
                    || !await player.OnMapAsync(() => Task.FromResult(player.TrySeal(fellAt, morph))))
                {
                    return;
                }

                await ShowSealAsync(session);
                await Task.Delay(SealTime, time);
                session = SessionStillOn(player, mapInstanceId);
                if (session == null || !await player.OnMapAsync(() => Task.FromResult(player.TryBreakSeal(fellAt))))
                {
                    return;
                }

                try
                {
                    await StandUpAtSavePointAsync(session, null);
                }
                catch
                {
                    player.FailToRevive();
                    throw;
                }
            }
            catch (Exception e)
            {
                logger.LogError(e, logLanguage[LogLanguageKey.REVIVE_TIMEOUT_FAILED], player.CharacterId);
                NosCoreMetrics.RecordFailure(FailureBoundary.ReviveTimeout);
            }
        });
    }

    private ClientSession? SessionStillOn(PlayerComponentBundle player, Guid? mapInstanceId) =>
        !player.HasLeft && player.MapInstance?.MapInstanceId == mapInstanceId
            ? sessionRegistry.GetSessionByCharacterId(player.CharacterId)
            : null;

    private async Task ShowSealAsync(ClientSession session)
    {
        var character = session.Character;
        character.SetVitals(Math.Max(1, character.MaxHp * SealedVitalsPercent / 100), Math.Max(1, character.MaxMp * SealedVitalsPercent / 100));
        if (character.MapInstance is { } map)
        {
            await map.SendPacketAsync(character.GenerateEff(SealEffect));
            await map.SendPacketAsync(character.GenerateCMode());
        }

        await BroadcastReviveAsync(session, character.PositionX, character.PositionY, inPlace: false);
        await session.SendPacketAsync(character.GenerateCond());
        await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.EnemyStolePowerOfProtection));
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
                await mapChangeService.BringHomeAsync(session);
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
            return !player.HasLeft && !player.IsAlive && player.MapInstance?.MapInstanceId == mapInstanceId
                && (session = sessionRegistry.GetSessionByCharacterId(player.CharacterId)) != null;
        }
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

        await character.SendPartyPanelAsync();
        await session.SendPacketAsync(character.GenerateStat());
    }
}
