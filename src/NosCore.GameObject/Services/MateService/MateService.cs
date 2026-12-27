//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using NosCore.Algorithm.LoyaltyService;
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
using NosCore.GameObject.Services.InventoryService;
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
        IPartnerSkillCatalog partnerSkillCatalog, ILoyaltyService loyaltyService, IGameEventDispatcher gameEvents,
        ITeamPresenceService teamPresence, ICardCatalog cardCatalog) : IMateService
    {

        public async Task<bool> GiveAsync(PlayerComponentBundle owner, short vnum, MateType mateType, byte level)
        {
            if (npcMonsters.GetNpcMonster(vnum) is not { } monster)
            {
                return false;
            }

            var joins = !owner.Mates.Values.Any(m => m.MateType == mateType && m.IsTeamMember);
            var mate = Adopt(new MateDto
            {
                CharacterId = owner.CharacterId,
                VNum = (short)monster.NpcMonsterVNum,
                MateType = mateType,
                Level = level,
                Loyalty = loyaltyService.NewMateLoyalty,
                Hp = monster.MaxHp,
                Mp = monster.MaxMp,
                IsTeamMember = joins
            }, monster, owner.Mates.Values, owner.Inventory, owner.Family?.MateHpPercent ?? 0);
            owner.Mates[mate.MateTransportId] = mate;
            if (joins && !owner.KeepsTeamAway())
            {
                var (x, y) = MatePlacement.Beside(owner, owner.MapInstance.Map, mate);
                await mate.SpawnAsync(owner, owner.MapInstance, x, y, partnerSkillCatalog);
                await mate.RefreshMovementAsync(gameEvents);
            }

            await owner.SendPacketsAsync(owner.GenerateMateRoster(partnerSkillCatalog));
            await teamPresence.ShowTeamAsync(owner);
            return true;
        }

        public async Task<List<Mate>> LoadAsync(long characterId, Inventory ownerInventory, int familyHpPercent = 0)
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

                mates.Add(Build(row, npcMonster, ownerInventory, familyHpPercent));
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

            // A partner's gear is found by its slot, so its maxima are only known now.
            mates.ForEach(mate => mate.FitToMaxima());
            return mates;
        }

        public Mate Adopt(MateDto row, NpcMonsterDto npcMonster, IEnumerable<Mate> existing, Inventory ownerInventory, int familyHpPercent = 0)
        {
            var mate = Build(row, npcMonster, ownerInventory, familyHpPercent);
            mate.PetSlot = (byte)existing.Count(s => s.MateType == row.MateType);
            mate.Refill();
            return mate;
        }

        private Mate Build(MateDto row, NpcMonsterDto npcMonster, Inventory ownerInventory, int familyHpPercent)
        {
            var mate = new Mate
            {
                NpcMonster = npcMonster,
                FamilyHpPercent = familyHpPercent,
                GearEffects = wearer => wearer.GearMadeFrom(ownerInventory).SelectMany(cardCatalog.GetItemBCards)
            };
            GameObjectMapper.CopyTo(row, mate);
            mate.MateTransportId = mateIdService.GetNextId();
            // A pet never rates below its kind's original rating, which also covers rows saved before ratings were kept.
            mate.StarRating = Math.Max(mate.StarRating, npcMonster.BaseStarRating);
            mateStatsService.ApplyLevel(mate);
            // One that was down when its owner left stands again, with next to nothing.
            mate.Hp = Math.Max(1, mate.Hp);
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

            // Loading gives out the slots in the order of the rows, and a partner's gear goes by its slot.
            foreach (var mate in held.OrderBy(m => m.PetSlot))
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
            return mates.Select(mate => mate.GenerateSheet(inventory, partnerSkills));
        }
    }
}
