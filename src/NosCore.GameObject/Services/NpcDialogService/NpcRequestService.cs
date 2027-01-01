//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using NodaTime;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapTeleporterService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.NpcDialogService
{
    public interface INpcRequestService
    {
        // Answers a req_npc: a player's shop, an NPC's dialog or quest talk, a signpost, a teleporter
        // or a monster's dialog.
        Task RequestAsync(ClientSession clientSession, RequestNpcPacket requestNpcPacket);
    }

    public class NpcRequestService(ILogger<NpcRequestService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, ISessionRegistry sessionRegistry,
            IGameEventDispatcher gameEvents, INpcDialogService npcDialogService, IProductionService production,
            IMapTeleporterService mapTeleporterService, IMinilandSignpostService signpostService, IShopOpeningService shopOpening, IClock clock)
        : INpcRequestService
    {
        private static readonly Duration TalkLockAfterSkill = Duration.FromSeconds(2.5);

        // A chest that takes a key is an object like the harvestable ones, without being one of them.
        private static bool IsLocked(NpcMonsterDto npc) =>
            npc is { Race: (byte)MonsterRace.Object, RaceType: (byte)ObjectRaceType.Collectable, CanCollect: false, VNumRequired: > 0 };

        public async Task RequestAsync(ClientSession clientSession, RequestNpcPacket requestNpcPacket)
        {
            var character = clientSession.Character;
            switch (requestNpcPacket.Type)
            {
                case VisualType.Player:
                    if (sessionRegistry.TryGetCharacter(s => s.VisualId == requestNpcPacket.TargetId, out var player)
                        && npcDialogService.IsWithinReach(character, player))
                    {
                        if (player.Shop is { IsClosed: false })
                        {
                            await clientSession.SendPacketAsync(player.GenerateNpcReq(AliveEntityExtension.PersonalShopDialog));
                        }

                        return;
                    }
                    break;
                case VisualType.Npc:
                    var npc = character.MapInstance.FindNpc(s => s.VisualId == requestNpcPacket.TargetId);
                    if (npc is { IsAlive: true } found && npcDialogService.IsWithinReach(character, found))
                    {
                        if (found.NpcMonster is { CanCollect: true })
                        {
                            await gameEvents.RaiseAsync(new NpcTalkedEvent(character, found));
                            return;
                        }

                        if (clock.GetCurrentInstant() < character.LastSkillUse + TalkLockAfterSkill)
                        {
                            await clientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotUseInCombat));
                            return;
                        }

                        if (found.NpcMonster is { } chest && IsLocked(chest) && character.Inventory.CountItem(chest.VNumRequired) == 0)
                        {
                            await clientSession.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NoKey));
                            return;
                        }

                        if (found.NpcMonster?.CookingDialog != null && found.World.TryGetComponent<ExpiryComponent>(found.Entity) is { } expiry)
                        {
                            if (expiry.ExpiresAt > clock.GetCurrentInstant())
                            {
                                await production.OpenCookingAsync(clientSession, found);
                            }
                            return;
                        }

                        if (await signpostService.VisitAsync(clientSession, found)
                            || await mapTeleporterService.StartAsync(character, found))
                        {
                            return;
                        }

                        npcDialogService.Open(character, found, NpcDialogWindow.Conversation);
                        if (await TalkMovedAQuestAsync(character, found))
                        {
                            return;
                        }

                        await found.AnswerRequestAsync(clientSession, shopOpening);
                        return;
                    }
                    break;
                case VisualType.Monster:
                    var monster = character.MapInstance.FindMonster(s => s.VisualId == requestNpcPacket.TargetId);
                    if (monster is { IsAlive: true } target && npcDialogService.IsWithinReach(character, target))
                    {
                        // A map object such as the Broken Red Plate is a monster that a quest names as its NPC.
                        if (await TalkMovedAQuestAsync(character, target))
                        {
                            return;
                        }

                        await clientSession.SendPacketAsync(new NpcReqPacket
                        {
                            Type = VisualType.Monster,
                            TargetId = target.VisualId,
                            Data = target.Dialog ?? 0
                        });
                        return;
                    }
                    break;
                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.VISUALTYPE_UNKNOWN], requestNpcPacket.Type);
                    return;
            }

            logger.LogWarning(logLanguage[LogLanguageKey.VISUALENTITY_DOES_NOT_EXIST], requestNpcPacket.TargetId);
        }

        // A talk that hands in quest items or meets a quest's objectives answers with the quest instead of the dialog.
        private async Task<bool> TalkMovedAQuestAsync(PlayerComponentBundle character, INonPlayableEntity entity)
        {
            var talk = new NpcTalkedEvent(character, entity);
            var open = talk.OpenQuests;
            var progressBefore = open.Sum(q => q.ObjectiveProgress.Values.Sum());
            await gameEvents.RaiseAsync(talk);
            return open.Any(q => q.ObjectivesCompletedOn != null) || open.Sum(q => q.ObjectiveProgress.Values.Sum()) != progressBefore;
        }
    }
}
