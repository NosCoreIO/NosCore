//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Ecs.Extensions;
using Microsoft.Extensions.Logging;
using NosCore.Core.Services.IdService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Ecs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Shared.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.MateService
{
    public class MateService(IDao<MateDto, long> mateDao, INpcMonsterCatalog npcMonsters,
        IIdService<Mate> mateIdService, IMateStatsService mateStatsService,
        ILogger<MateService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        IPartnerSkillCatalog partnerSkillCatalog) : IMateService
    {
        private const short NewMateLoyalty = 1000;

        public async Task GiveAsync(PlayerComponentBundle owner, short vnum, MateType mateType, byte level)
        {
            if (npcMonsters.GetNpcMonster(vnum) is not { } monster)
            {
                return;
            }

            var joins = !owner.Mates.Values.Any(m => m.MateType == mateType && m.IsTeamMember);
            var mate = Adopt(new MateDto
            {
                CharacterId = owner.CharacterId,
                VNum = (short)monster.NpcMonsterVNum,
                MateType = mateType,
                Level = level,
                Loyalty = NewMateLoyalty,
                Hp = monster.MaxHp,
                Mp = monster.MaxMp,
                IsTeamMember = joins
            }, monster, owner.Mates.Values);
            owner.Mates[mate.MateTransportId] = mate;
            if (joins)
            {
                var (x, y) = MatePlacement.Beside(owner, owner.MapInstance.Map, mate);
                await mate.SpawnAsync(owner, owner.MapInstance, x, y, partnerSkillCatalog);
                await owner.SendPacketAsync(mate.GenerateCond());
            }

            await owner.SendPacketsAsync(owner.GenerateMateRoster(partnerSkillCatalog));
            await owner.SendPacketAsync(owner.GeneratePinit());
            await owner.SendPacketsAsync(owner.Mates.Values.Where(m => m.IsTeamMember).Select(m => m.GeneratePst()));
        }

        public async Task<List<Mate>> LoadAsync(long characterId)
        {
            var rows = await mateDao.Where(s => s.CharacterId == characterId).ToListAsync();
            var mates = new List<Mate>();

            foreach (var row in rows.OrderBy(s => s.MateId))
            {
                var npcMonster = npcMonsters.GetNpcMonster(row.VNum);
                if (npcMonster == null)
                {
                    logger.LogWarning(logLanguage[LogLanguageKey.MATE_UNKNOWN_MONSTER],
                        row.MateId, row.VNum);
                    continue;
                }

                mates.Add(Build(row, npcMonster));
            }

            foreach (var group in mates.GroupBy(s => s.MateType))
            {
                byte slot = 0;
                var alreadyOut = false;
                foreach (var mate in group)
                {
                    mate.PetSlot = slot++;

                    if (!mate.IsTeamMember)
                    {
                        continue;
                    }

                    mate.IsTeamMember = !alreadyOut;
                    alreadyOut = true;
                }
            }

            return mates;
        }

        public Mate Adopt(MateDto row, NpcMonsterDto npcMonster, IEnumerable<Mate> existing)
        {
            var mate = Build(row, npcMonster);
            mate.PetSlot = (byte)existing.Count(s => s.MateType == row.MateType);
            mate.Hp = mate.MaxHp;
            mate.Mp = mate.MaxMp;
            return mate;
        }

        private Mate Build(MateDto row, NpcMonsterDto npcMonster)
        {
            var mate = new Mate { NpcMonster = npcMonster };
            GameObjectMapper.CopyTo(row, mate);
            mate.MateTransportId = mateIdService.GetNextId();
            // A pet never rates below its kind's original rating, which also covers rows saved before ratings were kept.
            mate.StarRating = Math.Max(mate.StarRating, npcMonster.BaseStarRating);
            mateStatsService.ApplyLevel(mate);
            mate.Hp = mate.Hp <= 0 ? mate.MaxHp : Math.Min(mate.Hp, mate.MaxHp);
            mate.Mp = Math.Min(mate.Mp, mate.MaxMp);
            return mate;
        }

        public async Task<bool> ReleaseAsync(PlayerComponentBundle owner, Mate mate)
        {
            if (!owner.Mates.TryRemove(mate.MateTransportId, out _))
            {
                return false;
            }

            await mate.DespawnAsync(owner.MapInstance);

            // Slots follow the order mates are loaded in, so the ones after it move up now rather than
            // on the next login, and a partner's equipment pocket moves with its slot.
            foreach (var next in owner.Mates.Values
                         .Where(s => s.MateType == mate.MateType && s.PetSlot > mate.PetSlot)
                         .OrderBy(s => s.PetSlot))
            {
                var from = next.EquipmentPocket;
                next.PetSlot--;
                var to = next.EquipmentPocket;
                if (from is not { } source || to is not { } target)
                {
                    continue;
                }

                foreach (var item in owner.Inventory.Values.Where(s => s.Type == source))
                {
                    item.Type = target;
                }
            }

            return true;
        }

        public async Task<bool> SaveAsync(long characterId, IEnumerable<Mate> mates)
        {
            var held = mates.ToList();
            var heldIds = held.Select(m => m.MateId).ToHashSet();
            // A mate of an unknown monster was never loaded, so not holding it doesn't mean it left.
            var released = (await mateDao.Where(m => m.CharacterId == characterId).ToListAsync())
                .Where(m => !heldIds.Contains(m.MateId) && npcMonsters.GetNpcMonster(m.VNum) != null)
                .Select(m => m.MateId).ToList();
            if (released.Count > 0 && await mateDao.TryDeleteAsync(released) == null)
            {
                return false;
            }

            foreach (var mate in held)
            {
                mate.StoreHealth();
                if (await mateDao.TryInsertOrUpdateAsync(GameObjectMapper.ToMateDto(mate)) is not { } stored)
                {
                    return false;
                }

                mate.MateId = stored.MateId;
            }

            return true;
        }

        public static IEnumerable<NosCore.Packets.Interfaces.IPacket> GenerateScPackets(
            IEnumerable<Mate> mates, InventoryService.Inventory inventory,
            IPartnerSkillCatalog partnerSkills)
        {
            return mates.Select(mate => mate.MateType == MateType.Pet
                ? (NosCore.Packets.Interfaces.IPacket)mate.GenerateScp()
                : mate.GenerateScn(inventory, partnerSkills));
        }
    }
}
