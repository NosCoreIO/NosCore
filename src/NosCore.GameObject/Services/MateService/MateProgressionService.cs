//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.MateExperienceService;
using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.PartnerAgilityService;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class MateProgressionService(IMateStatsService mateStatsService,
        IPartnerSkillCatalog partnerSkillCatalog, IPartnerAgilityService partnerAgilityService,
        IBuffService buffService, ICardCatalog cardCatalog,
        IMateExperienceService mateExperienceService) : IMateProgressionService
    {

        public async Task AddAgilityAsync(PlayerComponentBundle owner, byte monsterLevel)
        {
            if (owner.Mates.Values.FirstOrDefault(s => s.MateType == MateType.Partner && s.State == MateState.WithOwner) is not { } partner
                || partner.Specialist(owner.Inventory) is not { } card
                || card.Agility >= partnerAgilityService.MaxAgility)
            {
                return;
            }

            var gain = partnerAgilityService.GetAgilityGain(owner.Level, monsterLevel);
            if (gain == 0)
            {
                return;
            }

            card.Agility = (byte)Math.Min(card.Agility + gain, partnerAgilityService.MaxAgility);
            await owner.SendPacketAsync(partner.GenerateScn(owner.Inventory, partnerSkillCatalog));
            if (card.Agility == partnerAgilityService.MaxAgility)
            {
                await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PartnersAgilityMax));
                if (partner.Entity is { } entity)
                {
                    await owner.SendPacketAsync(entity.GenerateSayi(SayColorType.Yellow, Game18NConstString.PartnersAgilityMax));
                }
            }
        }

        public KillExperienceSplit SplitKillExperience(PlayerComponentBundle owner, double killExperience) =>
            mateExperienceService.SplitKillExperience(killExperience, StateOf(owner, MateType.Pet), StateOf(owner, MateType.Partner));

        private static TeamMateState StateOf(PlayerComponentBundle owner, MateType type) =>
            owner.Mates.Values.FirstOrDefault(s => s.IsTeamMember && s.MateType == type)?.State switch
            {
                null => TeamMateState.Absent,
                MateState.WithOwner => TeamMateState.Alive,
                _ => TeamMateState.KnockedOut,
            };

        public async Task AddKillExperienceAsync(PlayerComponentBundle owner, KillExperienceSplit split)
        {
            var bonus = buffService.GetActiveBuffs(owner).Sum(b => cardCatalog.GetCard(b.CardId)?.MateExperienceBonus ?? 0);
            foreach (var mate in owner.Mates.Values.Where(s => s.IsTeamMember))
            {
                var share = mate.MateType == MateType.Pet ? split.Pet : split.Partner;
                await AddExperienceAsync(owner, mate, share * (100 + bonus) / 100);
            }
        }

        public async Task AddExperienceAsync(PlayerComponentBundle owner, Mate mate, long experience)
        {
            if (experience <= 0)
            {
                return;
            }

            var leveledUp = false;
            mateStatsService.ApplyLevel(mate);
            // A gain worth a whole bar replaces what the bar held instead of adding to it.
            mate.Experience = experience >= mate.XpLoad ? experience : mate.Experience + experience;
            // A mate stays below its owner: the client refuses a partner of the same level.
            while (mate.XpLoad > 0 && mate.Experience >= mate.XpLoad && mate.Level + 1 < owner.Level)
            {
                mate.Experience -= mate.XpLoad;
                mate.Level++;
                mateStatsService.ApplyLevel(mate);
                leveledUp = true;
            }

            mate.Experience = Math.Min(mate.Experience, mate.XpLoad);

            if (leveledUp)
            {
                if (mate.RefillAfterLevelUp() is { } entity)
                {
                    await owner.MapInstance.SendPacketAsync(entity.GenerateEff(6));
                    await owner.MapInstance.SendPacketAsync(entity.GenerateEff(198));
                }

                await owner.SendPacketAsync(mate.GeneratePst());
            }

            await owner.SendPacketAsync(mate.MateType == MateType.Pet
                ? mate.GenerateScp()
                : mate.GenerateScn(owner.Inventory, partnerSkillCatalog));
        }
    }
}
