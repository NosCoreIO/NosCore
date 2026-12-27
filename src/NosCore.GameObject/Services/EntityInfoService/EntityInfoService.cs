//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ShellUpgradeOptionService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.FairyOptionService;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Core.I18N;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;

namespace NosCore.GameObject.Services.EntityInfoService
{
    // Handles the client `req_info` packet. Dispatch mirrors the official NosTale wire
    // shape captured from a live session:
    //
    //   req_info 1 <characterId>                    -> tc_info for the targeted player
    //   req_info 5 <npcMonsterVNum>                 -> e_info for the NPC monster TEMPLATE
    //                                                   (static catalog lookup, not map-scoped)
    //   req_info 12 <slot>                         -> r_info, which shows the price in the perfume window
    //   req_info 13 <slot>                         -> pa_suc with the options of that fairy
    //   req_info 14 <slot>                         -> su_suc with the shell of that gear
    //   req_info 15 <slot>                         -> zi_suc with the shell options of that gear
    //   req_info 6 <visualType> <visualId>          -> e_info for the LIVE entity on the
    //                                                   current map. TargetVNum is the
    //                                                   VisualType discriminator (1/2/3/…)
    //                                                   and MateVNum carries the VisualId.
    //
    // Type 6 is not mate-only — it's "info for any map entity"; the VisualType field picks
    // between player/npc/monster/mate, and the card shows the numbers of that very creature.
    public sealed class EntityInfoService(ILogger<EntityInfoService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry,
            INpcMonsterCatalog npcMonsters,
            IShellUpgradeOptionService shellUpgradeOptions)
        : IEntityInfoService
    {
        public async Task SendAsync(ClientSession session, ReqInfoType reqType, long targetVNum, long? mateVNum)
        {
            switch (reqType)
            {
                case ReqInfoType.PlayerInfo:
                    if (sessionRegistry.TryGetCharacter(s => s.VisualId == targetVNum, out var target))
                    {
                        await session.SendPacketAsync(target.GenerateReqInfo());
                    }
                    return;

                case ReqInfoType.NpcInfo:
                    // Static catalog lookup by NpcMonsterVNum — the client passes a VNum, not
                    // a map-scoped VisualId, because this request is used for tooltip/info
                    // on any NPC the client knows about (shop menus, inventory hover, etc).
                    var template = npcMonsters.GetNpcMonster((short)targetVNum);
                    if (template is null)
                    {
                        return;
                    }
                    await session.SendPacketAsync(template.GenerateNpcInfo());
                    return;

                case ReqInfoType.MateInfo:
                    if (mateVNum is { } visualId)
                    {
                        await HandleMapEntityInfoAsync(session, targetVNum, visualId);
                    }
                    else
                    {
                        await HandleMateInfoAsync(targetVNum);
                    }
                    return;

                case ReqInfoType.ItemInfo:
                    if (targetVNum is >= 0 and <= short.MaxValue
                        && session.Character.Inventory.LoadBySlotAndType((short)targetVNum, NoscorePocketType.Equipment)
                            ?.ItemInstance is WearableInstance perfumed)
                    {
                        await session.SendPacketAsync(new RInfoPacket
                        {
                            Answer = perfumed.IsBoundToAnother(session.Character.CharacterId) ? PerfumeAnswer.Accepted : PerfumeAnswer.Refused
                        });
                    }

                    return;

                case ReqInfoType.FairyOptions:
                    if (targetVNum is >= 0 and <= short.MaxValue
                        && session.Character.Inventory.LoadBySlotAndType((short)targetVNum, NoscorePocketType.Equipment)
                            ?.ItemInstance is WearableInstance fairy && fairy.IsFairy())
                    {
                        await session.SendPacketAsync(fairy.GeneratePaSuc());
                    }

                    return;

                case ReqInfoType.ShellOptions:
                    if (targetVNum is >= 0 and <= short.MaxValue
                        && session.Character.Inventory.LoadBySlotAndType((short)targetVNum, NoscorePocketType.Equipment)
                            ?.ItemInstance is WearableInstance { EquipmentOptions.Count: > 0 } gear)
                    {
                        await session.SendPacketAsync(shellUpgradeOptions.GenerateSuSuc(gear));
                    }

                    return;

                case ReqInfoType.BetOptions:
                    if (targetVNum is >= 0 and <= short.MaxValue
                        && session.Character.Inventory.LoadBySlotAndType((short)targetVNum, NoscorePocketType.Equipment)
                            ?.ItemInstance is WearableInstance
                        {
                            Item.EquipmentSlot: EquipmentType.MainWeapon or EquipmentType.SecondaryWeapon or EquipmentType.Armor
                        } bet)
                    {
                        await session.SendPacketAsync(shellUpgradeOptions.GenerateZiSuc(bet));
                    }

                    return;
                default:
                    logger.LogWarning(logLanguage[LogLanguageKey.UNHANDLED_REQINFO_TYPE], reqType);
                    return;
            }
        }

        // Mates are drawn as NPCs but live on their owner rather than in the map's NPC list.
        private async Task HandleMapEntityInfoAsync(ClientSession session, long targetVNum, long visualId)
        {
            var visualType = (VisualType)(int)targetVNum;
            var map = session.Character.MapInstance;
            EInfoNpcMonsterPacket? info;
            switch (visualType)
            {
                case VisualType.Npc when sessionRegistry.FindMate(map, visualId) is MateComponentBundle { Mate: var mate }:
                    info = sessionRegistry.TryGetCharacter(s => s.CharacterId == mate.CharacterId, out var owner)
                        ? mate.GenerateNpcInfo(owner.Inventory) : null;
                    break;
                case VisualType.Npc:
                    info = map.FindNpc(n => n.VisualId == visualId)?.GenerateNpcInfo();
                    break;
                case VisualType.Monster:
                    info = map.FindMonster(m => m.VisualId == visualId)?.GenerateNpcInfo();
                    break;
                default:
                    logger.LogDebug(logLanguage[LogLanguageKey.REQINFO_UNSUPPORTED_VISUAL_TYPE], visualType, visualId);
                    return;
            }

            if (info != null)
            {
                await session.SendPacketAsync(info);
            }
        }

        // `req_info 6 <mateTransportId>` (single-arg form) — mate / partner info card.
        // There is no runtime Mates collection on the character yet (see
        // Database/Entities/Mate.cs), so we log the miss and no-op, which is also what an
        // unknown mate id gets.
        private Task HandleMateInfoAsync(long targetVNum)
        {
            logger.LogDebug(logLanguage[LogLanguageKey.REQINFO_MATE_NOT_WIRED],
                targetVNum);
            return Task.CompletedTask;
        }
    }
}
