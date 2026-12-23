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
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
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
    //   req_info 13 <slot>                         -> pa_suc with the options of that fairy
    //   req_info 14 <slot>                         -> su_suc with the shell of that gear
    //   req_info 15 <slot>                         -> zi_suc with the shell options of that gear
    //   req_info 6 <visualType> <visualId>          -> e_info for the LIVE entity on the
    //                                                   current map. TargetVNum is the
    //                                                   VisualType discriminator (1/2/3/…)
    //                                                   and MateVNum carries the VisualId.
    //
    // Type 6 is not mate-only — it's "info for any map entity"; the VisualType field picks
    // between player/npc/monster/mate. For NPC (2) and monster (3) branches we use the same
    // NpcMonsterDto template the in-packet carries.
    public sealed class EntityInfoService(ILogger<EntityInfoService> logger,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry,
            INpcMonsterCatalog npcMonsters,
            IGameLanguageLocalizer gameLanguageLocalizer,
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
                        await session.SendPacketAsync(target.GenerateReqInfo(gameLanguageLocalizer, session.Character.AccountLanguage));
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
                    await session.SendPacketAsync(template.GenerateNpcInfo(session.Character.AccountLanguage));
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

        // `req_info 6 <visualType> <visualId>` — live-map entity lookup. TargetVNum is the
        // VisualType byte (1 player, 2 npc, 3 monster, 9 pet/mate) and MateVNum is the
        // VisualId of the clicked entity on the current map.
        private async Task HandleMapEntityInfoAsync(ClientSession session, long targetVNum, long visualId)
        {
            var visualType = (VisualType)(int)targetVNum;
            NpcMonsterDto? template = null;
            switch (visualType)
            {
                case VisualType.Npc:
                    var npcLookup = session.Character.MapInstance.FindNpc(n => n.VisualId == visualId);
                    template = npcLookup?.NpcMonster;
                    break;
                case VisualType.Monster:
                    var monsterLookup = session.Character.MapInstance.FindMonster(m => m.VisualId == visualId);
                    template = monsterLookup?.NpcMonster;
                    break;
                default:
                    logger.LogDebug(logLanguage[LogLanguageKey.REQINFO_UNSUPPORTED_VISUAL_TYPE], visualType, visualId);
                    return;
            }

            if (template is null)
            {
                return;
            }

            await session.SendPacketAsync(template.GenerateNpcInfo(session.Character.AccountLanguage));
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
