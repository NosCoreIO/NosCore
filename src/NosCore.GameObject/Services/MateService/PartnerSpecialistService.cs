//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Algorithm.PartnerAgilityService;
using NosCore.Algorithm.PartnerSkillRankService;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class PartnerSpecialistService(IInventoryService inventoryService, IClock clock, IPartnerSkillCatalog partnerSkillCatalog, IMateSkillCastService skillCast,
            IPartnerSkillRankService partnerSkillRankService,
            IPartnerAgilityService partnerAgilityService, IRandomProvider random, TimeProvider time,
            IGameEventDispatcher gameEvents)
        : IPartnerSpecialistService, ISingletonService
    {
        private const short CooldownSeconds = 30;
        private const short CoolingDown = -10;
        private const short TransformDelayMilliseconds = 5000;
        private const int LearnDelayMilliseconds = 3000;
        private const DelayPacketType LearnDelayType = DelayPacketType.CancelThornBushInvocation;
        private const int TransformEffect = 196;
        private const uint TransformAnimation = 10;

        public IReadOnlyList<SkillDto?> Skills(PlayerComponentBundle owner, Mate partner) =>
            partner.SpecialistSkills(owner.Inventory, partnerSkillCatalog);

        public async Task<bool> CastAsync(PlayerComponentBundle owner, long mateTransportId, int slot, IAliveEntity target)
        {
            if (!owner.Mates.TryGetValue(mateTransportId, out var partner)
                || partner.Specialist(owner.Inventory) is not { } card)
            {
                return false;
            }

            var skills = Skills(owner, partner);
            var index = skills.ToList().FindIndex(s => s?.CastId == slot);
            if (index < 0 || skills[index] is not { } skill
                || !await skillCast.CastAsync(owner, partner, skill, target, card.PartnerSkillRank(index)))
            {
                return false;
            }

            if (partner.Entity is { } entity && entity.NextUsableAt.TryGetValue(skill.SkillVNum, out var readyAt))
            {
                entity.PendingResets[index] = readyAt;
            }

            return true;
        }

        // The client takes every skill of a new list as ready, so the ones still cooling down follow it.
        private async Task ShowCooldownsAsync(PlayerComponentBundle owner, MateComponentBundle partner, IReadOnlyList<SkillDto?> skills)
        {
            var now = clock.GetCurrentInstant();
            for (var slot = 0; slot < skills.Count; slot++)
            {
                if (skills[slot] is not { } skill || !partner.NextUsableAt.TryGetValue(skill.SkillVNum, out var readyAt) || readyAt <= now)
                {
                    continue;
                }

                partner.PendingResets[slot] = readyAt;
                var left = (short)((readyAt - now).TotalMilliseconds / 100);
                // A card can have made this cooldown longer than the skill's own.
                var cooldown = Math.Max(skill.Cooldown, left);
                await owner.SendPacketAsync(new PsrPacket
                {
                    Type = CoolingDown,
                    SkillSlot = (byte)slot,
                    Maximum = cooldown,
                    Value = (short)(cooldown - left),
                });
            }
        }

        public async Task ToggleAsync(PlayerComponentBundle owner)
        {
            if (owner.IsVehicled || TeamPartner(owner) is not { } partner)
            {
                return;
            }

            if (partner.SpecialistMorph != null)
            {
                await UntransformAsync(owner, partner);
                return;
            }

            if (partner.Specialist(owner.Inventory) is not { } specialist)
            {
                await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NoSpecialistCardEquipped));
                return;
            }

            var now = clock.GetCurrentInstant();
            if (partner.SpecialistCooldownEndsAt > now)
            {
                await owner.SendPacketsAsync(owner.GenerateRefusal(Game18NConstString.CantTrasformWithSideEffect,
                    4, (short)Math.Ceiling((partner.SpecialistCooldownEndsAt - now).TotalSeconds)));
                return;
            }

            await owner.StartDelayAsync(new PdelayPacket
            {
                Type = DelayPacketType.Locomotion,
                Delay = TransformDelayMilliseconds,
                Packet = new PslPacket { Type = PslPacketType.Wear }
            }, specialist.Id, now);
        }

        public async Task TransformAsync(PlayerComponentBundle owner)
        {
            if (TeamPartner(owner) is not { Entity: { } entity } partner
                || partner.SpecialistMorph != null
                || partner.Specialist(owner.Inventory) is not { } specialist
                || !owner.TryCompleteDelay(DelayPacketType.Locomotion, specialist.Id, clock.GetCurrentInstant()))
            {
                return;
            }

            partner.SpecialistMorph = specialist.Item.Morph;
            partner.SpecialistName = specialist.Item.PartnerSpecialistName;
            partner.SpecialistSpeed = specialist.Item.Speed;
            entity.Morph = partner.Morph;
            await RefreshAsync(owner, partner, entity);
            await owner.SendPartyPanelAsync();
            await SendAsync(owner, entity.GenerateEff(TransformEffect));
            await SendAsync(owner, new GuriPacket
            {
                Type = GuriPacketType.CharacterAnimation,
                Argument = (uint)VisualType.Npc,
                EntityId = entity.VisualId,
                Value = TransformAnimation,
                SecondValue = 0
            });
        }

        public async Task UntransformAsync(PlayerComponentBundle owner, Mate partner)
        {
            if (partner.SpecialistMorph == null)
            {
                return;
            }

            partner.SpecialistMorph = null;
            partner.SpecialistName = 0;
            partner.SpecialistSpeed = 0;
            var cooldownEndsAt = clock.GetCurrentInstant() + Duration.FromSeconds(CooldownSeconds);
            partner.SpecialistCooldownEndsAt = cooldownEndsAt;
            await owner.SendPacketAsync(new DpskiPacket());
            if (partner.Entity is { } entity)
            {
                entity.Morph = partner.Morph;
                await RefreshAsync(owner, partner, entity);
            }

            await owner.SendPartyPanelAsync();
            await owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Red, Game18NConstString.DurationOfSideEffect,
                4, CooldownSeconds));
            await owner.SendPacketAsync(new PsdPacket { SpCooldown = CooldownSeconds });
            _ = EndCooldownAsync(owner, partner, cooldownEndsAt);
        }

        private async Task EndCooldownAsync(PlayerComponentBundle owner, Mate partner, Instant endsAt)
        {
            await Task.Delay(TimeSpan.FromSeconds(CooldownSeconds), time);
            // A later untransform started a cooldown of its own, which ends on its own timer.
            if (partner.SpecialistCooldownEndsAt != endsAt)
            {
                return;
            }

            await owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Red, Game18NConstString.SideEffectTransformationVanished));
            await owner.SendPacketAsync(new PsdPacket { SpCooldown = 0 });
        }

        private async Task RefreshAsync(PlayerComponentBundle owner, Mate partner, MateComponentBundle entity)
        {
            var partnerSkills = Skills(owner, partner);
            await partner.RefreshMovementAsync(gameEvents);
            await SendAsync(owner, entity.GenerateCMode());
            await owner.SendPacketAsync(partner.GenerateScn(owner.Inventory, partnerSkillCatalog));
            if (partner.SpecialistMorph != null)
            {
                await owner.SendPacketAsync(partnerSkills.GeneratePski());
                await ShowCooldownsAsync(owner, entity, partnerSkills);
            }

            await SendAsync(owner, entity.GenerateOut());
            await SendAsync(owner, entity.GenerateIn(partnerSkills));
        }

        public async Task LearnSkillAsync(PlayerComponentBundle owner, byte petSlot, byte skillSlot, bool barDone)
        {
            if (owner.Mates.Values.FirstOrDefault(s => s.MateType == MateType.Partner && s.PetSlot == petSlot) is not { } partner)
            {
                return;
            }

            if (!partner.IsTeamMember)
            {
                await owner.SendPacketsAsync(owner.GenerateRefusal(Game18NConstString.PartnerMustAccompanying));
                return;
            }

            if (partner.Specialist(owner.Inventory) is not { } card)
            {
                await owner.SendPacketsAsync(owner.GenerateRefusal(Game18NConstString.EquipPartnerWithSpecialist));
                return;
            }

            if (partner.SpecialistMorph != null)
            {
                await SayAsync(owner, Game18NConstString.CancelPartnerSpecialist);
                return;
            }

            if (skillSlot >= partnerSkillCatalog.CardSkills(card).Count)
            {
                return;
            }

            if (card.PartnerSkillRank(skillSlot) != SpPartnerRank.NotIdentifiedYet)
            {
                await SayAsync(owner, Game18NConstString.PartnerHasSkill);
                return;
            }

            if (card.Agility < partnerAgilityService.MaxAgility)
            {
                await owner.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.PartnerNeedAgility));
                return;
            }

            var now = clock.GetCurrentInstant();
            if (!barDone)
            {
                await owner.StartDelayAsync(new PdelayPacket
                {
                    Type = LearnDelayType,
                    Delay = LearnDelayMilliseconds,
                    Packet = new PsopPacket { PetSlot = petSlot, SkillSlot = skillSlot, Option = 1 }
                }, (card.Id, skillSlot), now);
                return;
            }

            if (!owner.TryCompleteDelay(LearnDelayType, (card.Id, skillSlot), now))
            {
                return;
            }

            card.SetPartnerSkillRank(skillSlot, RollRank());
            card.Agility = 0;
            await owner.SendPacketAsync(I18NPackets.Modali(1, Game18NConstString.YourPartnerNowHasSkill));
            await owner.SendPacketAsync(partner.GenerateScn(owner.Inventory, partnerSkillCatalog));
        }

        public async Task UseSkillTicketAsync(PlayerComponentBundle owner, InventoryItemInstance ticket, UseItemPacket packet)
        {
            var resetsAll = ticket.ItemInstance.Item.Effect == ItemEffectType.PartnerSkillTicketAll;
            if (packet.TargetType is not { } petSlot || packet.TargetSlot is not { } skillSlot
                || owner.Mates.Values.FirstOrDefault(s => s.MateType == MateType.Partner && s.PetSlot == (byte)petSlot) is not { } partner)
            {
                return;
            }

            if (!partner.IsTeamMember)
            {
                await owner.SendPacketsAsync(owner.GenerateRefusal(Game18NConstString.PartnerMustAccompanying));
                return;
            }

            if (partner.Specialist(owner.Inventory) is not { } card)
            {
                await owner.SendPacketsAsync(owner.GenerateRefusal(Game18NConstString.EquipPartnerWithSpecialist));
                return;
            }

            if (partner.SpecialistMorph != null)
            {
                await SayAsync(owner, Game18NConstString.CancelPartnerSpecialist);
                return;
            }

            var slots = Enumerable.Range(0, partnerSkillCatalog.CardSkills(card).Count).ToList();
            if (skillSlot < 0 || skillSlot >= slots.Count)
            {
                return;
            }

            var learned = slots.Where(slot => card.PartnerSkillRank(slot) != SpPartnerRank.NotIdentifiedYet).ToList();
            if (resetsAll && learned.Count == 0)
            {
                await SayAsync(owner, Game18NConstString.SpecialistMustHasOneSkill);
                return;
            }

            if (!resetsAll && !learned.Contains(skillSlot))
            {
                await SayAsync(owner, Game18NConstString.SkillLevelInsufficient);
                return;
            }

            var hasRankS = (resetsAll ? learned : [skillSlot]).Any(slot => card.PartnerSkillRank(slot) == SpPartnerRank.S);
            if (!resetsAll && hasRankS)
            {
                await SayAsync(owner, Game18NConstString.CannotUseIfSkillLevelReached);
                return;
            }

            if (packet.Mode == 0)
            {
                await owner.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = new UseItemPacket
                    {
                        VisualType = owner.VisualType,
                        VisualId = owner.VisualId,
                        Type = ticket.Type.ToPocketType(),
                        Slot = ticket.Slot,
                        Mode = 1,
                        Parameter = packet.Parameter,
                        TargetType = petSlot,
                        TargetSlot = skillSlot
                    },
                    Question = !resetsAll ? Game18NConstString.AskChangeSkillLevelChosen
                        : hasRankS ? Game18NConstString.PartnersSResetItQuestion
                        : Game18NConstString.WantToChangeAllSkillLevels
                });
                return;
            }

            if (ticket.ItemInstance.Item.Effect == ItemEffectType.PartnerSkillUpgradeTicket)
            {
                card.SetPartnerSkillRank(skillSlot, card.PartnerSkillRank(skillSlot) + 1);
            }
            else
            {
                foreach (var slot in resetsAll ? learned : [skillSlot])
                {
                    card.SetPartnerSkillRank(slot, SpPartnerRank.NotIdentifiedYet);
                }

                card.Agility = partnerAgilityService.MaxAgility;
            }

            await owner.UseUpOneAsync(inventoryService, ticket);
            await owner.SendPacketAsync(partner.GenerateScn(owner.Inventory, partnerSkillCatalog));
            await SayAsync(owner, resetsAll ? Game18NConstString.AllSkillReset : Game18NConstString.SkillLevelChanged);
        }

        private SpPartnerRank RollRank()
        {
            var ranks = Enumerable.Range(partnerSkillRankService.MinRank,
                    partnerSkillRankService.MaxRank - partnerSkillRankService.MinRank + 1)
                .Select(rank => (byte)rank)
                .ToList();
            var roll = random.NextDouble() * ranks.Sum(partnerSkillRankService.GetWeight);
            foreach (var rank in ranks)
            {
                roll -= partnerSkillRankService.GetWeight(rank);
                if (roll < 0)
                {
                    return (SpPartnerRank)rank;
                }
            }

            return (SpPartnerRank)ranks[^1];
        }

        private static Task SayAsync(PlayerComponentBundle owner, Game18NConstString message) =>
            owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, message));

        private static Mate? TeamPartner(PlayerComponentBundle owner) =>
            owner.Mates.Values.FirstOrDefault(s => s.MateType == MateType.Partner && s.IsTeamMember && s.Entity != null);

        // Broadcasting a hidden owner's mates would put the owner back on screen.
        private static Task SendAsync(PlayerComponentBundle owner, IPacket packet) =>
            owner.Invisible ? owner.SendPacketAsync(packet) : owner.MapInstance.SendPacketAsync(packet);
    }
}
