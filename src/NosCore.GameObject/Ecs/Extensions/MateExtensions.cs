//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Networking;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Ecs.Extensions
{
    public static class MateExtensions
    {
        public const short PickUpAuraEffect = 3007;

        // The client shows the creature's own name, in its own language, for a mate sent under this name.
        public const string NoNameGiven = "@";
        public const short PickUpAuraDelayMilliseconds = 5000;

        private const short SkillCoolingDown = -10;

        private const short UnhappyEffect = 5003;
        private const short UnhappyDelayMilliseconds = 10000;
        private const short UnhappyLoyalty = 100;

        // A pet that picks up items shows it every few seconds while it is out, and one low on loyalty that instead.
        public static EffectComponent AmbientEffect(this Mate mate) =>
            mate.MateType == MateType.Pet && mate.Loyalty < UnhappyLoyalty ? new EffectComponent(UnhappyEffect, UnhappyDelayMilliseconds)
            : mate.CanPickUp ? new EffectComponent(PickUpAuraEffect, PickUpAuraDelayMilliseconds) : new EffectComponent(0, 0);

        public static void RefreshAmbientEffect(this MateComponentBundle entity, Mate mate)
        {
            var effect = mate.AmbientEffect();
            entity.Effect = effect.Effect;
            entity.EffectDelay = effect.EffectDelay;
        }

        public static void SetLoyalty(this Mate mate, int loyalty)
        {
            mate.Loyalty = (short)loyalty;
            mate.Entity?.RefreshAmbientEffect(mate);
        }

        public static Task RestAsync(this MateComponentBundle mate)
        {
            mate.IsSitting = !mate.IsSitting;
            return mate.MapInstance.SendPacketAsync(mate.GenerateRest());
        }

        // A mate goes for a monster, or for a player or a NosMate on the owner's map, the casting mate included.
        public static IAliveEntity? SkillTarget(this PlayerComponentBundle owner, ISessionRegistry sessionRegistry,
            VisualType targetType, long targetId)
        {
            var map = owner.MapInstance;
            return targetType switch
            {
                VisualType.Monster => map.FindMonster(s => s.VisualId == targetId),
                VisualType.Player => sessionRegistry.GetClientSessionOnMap(map.MapInstanceId, targetId) is { HasPlayerEntity: true } session
                    ? session.Character
                    : null,
                VisualType.Npc => sessionRegistry.FindMate(map, targetId),
                _ => null
            };
        }

        // Mates are drawn as NPCs but live on their owner rather than in the map's NPC list.
        public static IAliveEntity? FindMate(this ISessionRegistry sessionRegistry, MapInstance map, long visualId) =>
            sessionRegistry.GetClientSessionsByMapInstance(map.MapInstanceId)
                .Characters()
                .SelectMany(p => p.Mates.Values)
                .Select(m => m.Entity)
                .OfType<IAliveEntity>()
                .FirstOrDefault(e => e.VisualId == visualId && ReferenceEquals(e.MapInstance, map));

        public static ScpPacket GenerateScp(this Mate mate)
        {
            return new ScpPacket
            {
                PetId = mate.PetSlot,
                NpcMonsterVNum = mate.VNum,
                TransportId = mate.MateTransportId,
                Level = mate.Level,
                Loyalty = mate.Loyalty,
                Experience = mate.Experience,
                AttackClass = (AttackType)mate.NpcMonster.AttackClass,
                AttackUpgrade = mate.Attack,
                DamageMinimum = mate.DamageMinimum,
                DamageMaximum = mate.DamageMaximum,
                Concentrate = mate.Concentrate,
                CriticalChance = mate.CriticalChance,
                CriticalRate = mate.CriticalRate,
                DefenceUpgrade = mate.Defence,
                CloseDefence = mate.CloseDefence,
                DefenceDodge = mate.Dodge,
                DistanceDefence = mate.DistanceDefence,
                DistanceDefenceDodge = mate.Dodge,
                MagicDefence = mate.MagicDefence,
                Element = mate.NpcMonster.Element,
                FireResistance = mate.NpcMonster.FireResistance,
                WaterResistance = mate.NpcMonster.WaterResistance,
                LightResistance = mate.NpcMonster.LightResistance,
                DarkResistance = mate.NpcMonster.DarkResistance,
                Hp = mate.CurrentHp,
                MaxHp = mate.MaxHp,
                Mp = mate.CurrentMp,
                MaxMp = mate.MaxMp,
                IsTeamMember = mate.IsTeamMember,
                XpLoad = mate.XpLoad,
                CanPickUp = mate.CanPickUp,
                Name = mate.WireName(),
                IsSummonable = mate.IsSummonable,
                Unknow3 = mate.StarRating,
                // The client divides the pet page's training percentage by this; traces send 1 for an untrained pet.
                Unknow8 = 1
            };
        }

        /// <summary>The partner specialist card the partner wears, whether or not it is transformed.</summary>
        public static SpecialistInstance? Specialist(this Mate mate, Inventory inventory)
        {
            var pocket = mate.EquipmentPocket;
            return pocket == null
                ? null
                : inventory.LoadBySlotAndType(EquipmentType.Sp, pocket.Value)?.ItemInstance as SpecialistInstance;
        }

        /// <summary>
        /// The skill bar of the partner specialist the partner is transformed into, if any: one entry per skill of the
        /// card, null for a skill the partner has not learned yet.
        /// </summary>
        public static IReadOnlyList<SkillDto?> SpecialistSkills(this Mate partner, Inventory inventory,
            IPartnerSkillCatalog partnerSkillCatalog) =>
            partner.SpecialistMorph != null && partner.Specialist(inventory) is { } specialist
                ? partnerSkillCatalog.CardSkills(specialist)
                    .Select((skill, slot) => specialist.PartnerSkillRank(slot) == SpPartnerRank.NotIdentifiedYet ? null : skill)
                    .ToList()
                : [];

        public static PSkiPacket GeneratePski(this IReadOnlyList<SkillDto?> skills) => new()
        {
            FirstSkill = SkillAt(skills, 0),
            SecondSkill = skills.Count > 1 ? SkillAt(skills, 1) : null,
            ThirdSkill = skills.Count > 2 && skills[2] is { } third ? third.SkillVNum : null
        };

        public static PetskiPacket GeneratePetski(this IReadOnlyList<SkillDto> skills) => new()
        {
            FirstSkillVNum = SkillAt(skills, 0, -1),
            SecondSkillVNum = SkillAt(skills, 1, -1),
            ThirdSkillVNum = SkillAt(skills, 2, -1)
        };

        private static short SkillAt(IReadOnlyList<SkillDto?>? skills, int slot, short empty = 0) =>
            skills != null && slot < skills.Count && skills[slot] is { } skill ? skill.SkillVNum : empty;

        public static ScnPacket.ScSkillDetails? PartnerSkillDetails(this SpecialistInstance card,
            IReadOnlyList<SkillDto> cardSkills, int slot) =>
            slot < cardSkills.Count
                ? new ScnPacket.ScSkillDetails { SkillId = cardSkills[slot].SkillVNum, Rank = card.PartnerSkillRank(slot) }
                : null;

        // The partner window shows an empty slot for a skill the partner has not learned yet.
        private static ScnPacket.ScSkillDetails? LearnedSkillDetails(this SpecialistInstance card,
            IReadOnlyList<SkillDto> cardSkills, int slot) =>
            slot < cardSkills.Count && card.PartnerSkillRank(slot) == SpPartnerRank.NotIdentifiedYet
                ? new ScnPacket.ScSkillDetails()
                : card.PartnerSkillDetails(cardSkills, slot);

        public static ScnPacket GenerateScn(this Mate mate, Inventory inventory,
            IPartnerSkillCatalog partnerSkills)
        {
            var specialist = mate.Specialist(inventory);
            var cardSkills = specialist is null ? [] : partnerSkills.CardSkills(specialist);
            var gear = mate.GearStats(inventory);
            return new ScnPacket
            {
                PetId = mate.PetSlot,
                NpcMonsterVNum = mate.VNum,
                TransportId = mate.MateTransportId,
                Level = mate.Level,
                Loyalty = mate.Loyalty,
                Experience = mate.Experience,
                WeaponInstanceDetails = mate.Gear(inventory, EquipmentType.MainWeapon),
                ArmorInstanceDetails = mate.Gear(inventory, EquipmentType.Armor),
                GauntletInstanceDetails = mate.Gear(inventory, EquipmentType.Gloves),
                BootsInstanceDetails = mate.Gear(inventory, EquipmentType.Boots),
                AttackClass = (AttackType)mate.NpcMonster.AttackClass,
                AttackUpgrade = (byte)(mate.NpcMonster.AttackUpgrade + gear.MainWeaponUpgrade),
                MinimumAttack = mate.DamageMinimum + gear.MinHit,
                MaximumAttack = mate.DamageMaximum + gear.MaxHit,
                Precision = mate.Concentrate + gear.HitRate,
                CriticalRate = mate.CriticalChance + gear.CriticalChance,
                CriticalDamageRate = mate.CriticalRate + gear.CriticalRate,
                DefenceUpgrade = (short)(mate.NpcMonster.DefenceUpgrade + gear.ArmourUpgrade),
                Defence = mate.CloseDefence + gear.CloseDefence,
                DefenceDodge = mate.Dodge + gear.DefenceDodge,
                DistanceDefence = mate.DistanceDefence + gear.DistanceDefence,
                DistanceDodge = mate.Dodge + gear.DistanceDefenceDodge,
                MagicDefence = mate.MagicDefence + gear.MagicDefence,
                Element = gear.Element != ElementType.Neutral ? (byte)gear.Element : mate.NpcMonster.Element,
                FireResistance = mate.NpcMonster.FireResistance + gear.FireResistance,
                WaterResistance = mate.NpcMonster.WaterResistance + gear.WaterResistance,
                LightResistance = mate.NpcMonster.LightResistance + gear.LightResistance,
                DarkResistance = mate.NpcMonster.DarkResistance + gear.DarkResistance,
                Hp = mate.CurrentHp,
                HpMax = mate.MaxHp,
                Mp = mate.CurrentMp,
                MpMax = mate.MaxMp,
                IsTeamMember = mate.IsTeamMember,
                LevelXp = (int)mate.XpLoad,
                Name = mate.WireName(),
                MorphId = mate.Morph,
                IsSummonable = mate.IsSummonable,
                SpDetails = specialist is null
                    ? null
                    : new ScnPacket.ScSpDetails { ItemId = specialist.ItemVNum, AgilityPercentage = specialist.Agility },
                Skill1Details = specialist?.LearnedSkillDetails(cardSkills, 0),
                Skill2Details = specialist?.LearnedSkillDetails(cardSkills, 1),
                Skill3Details = specialist?.LearnedSkillDetails(cardSkills, 2),
                Unknown6 = specialist is null ? null : (byte)0,
                SpecialistName = mate.SpecialistName
            };
        }

        // What someone who starts seeing the mate is sent.
        public static IEnumerable<IPacket> Introduce(this MateComponentBundle entity, IReadOnlyList<SkillDto?> skills) =>
            [entity.Appear(skills), .. entity.GenerateMarks(entity.World.Now)];

        public static IEnumerable<IPacket> Introduce(this Mate mate, PlayerComponentBundle owner, IPartnerSkillCatalog partnerSkillCatalog) =>
            mate.Entity is { } entity ? entity.Introduce(mate.SpecialistSkills(owner.Inventory, partnerSkillCatalog)) : [];

        // A hidden owner's mate would put the owner back on screen, so only they are shown it.
        public static Task ShowAsync(this Mate mate, PlayerComponentBundle owner, MapInstance mapInstance,
            IPartnerSkillCatalog partnerSkillCatalog)
        {
            var introduction = mate.Introduce(owner, partnerSkillCatalog);
            return owner.Invisible ? owner.SendPacketsAsync(introduction) : mapInstance.SendPacketsAsync(introduction);
        }

        // The NPC shape every non-player entity shares, filled in with what marks it as someone's mate.
        private static InPacket Appear(this MateComponentBundle entity, IReadOnlyList<SkillDto?> skills)
        {
            var mate = entity.Mate;
            var packet = entity.GenerateIn(SpawnEffectType.NoEffect);
            packet.Direction = mate.Direction;
            if (packet.InNonPlayerSubPacket is { } npc)
            {
                npc.GroupEffect = 3;
                npc.Owner = mate.CharacterId;
                npc.Morph = mate.Morph;
                npc.PartnerSlot = mate.MateType == MateType.Partner ? mate.PetSlot : null;
                npc.HasMorph = mate.MateType == MateType.Partner && mate.Morph != -1;
                npc.Name = mate.WireName();
                npc.Title = mate.SpecialistName;
                // The client fires a pet's skill bar only when it is marked.
                npc.MateType = mate.MateType == MateType.Partner ? MateVisualType.Partner : MateVisualType.Pet;
                npc.Skill1 = SkillAt(skills, 0);
                npc.Skill2 = SkillAt(skills, 1);
                npc.Skill3 = SkillAt(skills, 2);
                npc.Unknow7 = mate.StarRating;
            }

            return packet;
        }

        public static PinitSubPacket GenerateSubPinit(this Mate mate)
        {
            return new PinitSubPacket
            {
                VisualType = VisualType.Npc,
                VisualId = mate.MateTransportId,
                GroupPosition = (int)mate.MateType,
                Level = mate.Level,
                Name = mate.WireName(),
                Unknown = -1,
                IsPartner = mate.MateType == MateType.Partner,
                VNum = mate.SpecialistMorph ?? mate.VNum,
                // The party panel shows this text in place of the partner's own name; 0 keeps the name.
                Race = (short)mate.SpecialistName
            };
        }

        public static void StoreHealth(this Mate mate)
        {
            if (mate.Entity is { } entity)
            {
                var (maxHp, maxMp) = mate.OwnMaxima;
                mate.Hp = Math.Min(entity.Hp, maxHp);
                mate.Mp = Math.Min(entity.Mp, maxMp);
            }
        }

        public static void Refill(this Mate mate)
        {
            if (mate.Entity is { } entity)
            {
                entity.Hp = entity.MaxHp;
                entity.Mp = entity.MaxMp;
                return;
            }

            (mate.Hp, mate.Mp) = mate.OwnMaxima;
        }

        // A level gained refills the mate, and its entity on the map when it is out.
        public static Ecs.MateComponentBundle? RefillAfterLevelUp(this Mate mate)
        {
            mate.ApplyLevelToEntity();
            mate.Refill();
            return mate.Entity;
        }

        // A level lost keeps what the mate had, cut down to what the lower level holds.
        public static void FitToLevel(this Mate mate)
        {
            mate.Experience = Math.Min(mate.Experience, Math.Max(mate.XpLoad - 1, 0));
            if (mate.ApplyLevelToEntity() is { } entity)
            {
                entity.Hp = Math.Min(entity.Hp, entity.MaxHp);
                entity.Mp = Math.Min(entity.Mp, entity.MaxMp);
                return;
            }

            mate.FitToMaxima();
        }

        public static void FitToMaxima(this Mate mate)
        {
            var (maxHp, maxMp) = mate.OwnMaxima;
            mate.Hp = Math.Min(mate.Hp, maxHp);
            mate.Mp = Math.Min(mate.Mp, maxMp);
        }

        private static Ecs.MateComponentBundle? ApplyLevelToEntity(this Mate mate)
        {
            if (mate.Entity is not { } entity)
            {
                return null;
            }

            entity.Level = mate.Level;
            (entity.MaxHp, entity.MaxMp) = MateVitalityService.MaximaOf(mate, entity.BuffState()?.Values ?? []);
            return entity;
        }

        public static async Task SpawnAsync(this Mate mate, PlayerComponentBundle owner, MapInstance mapInstance,
            short x, short y, IPartnerSkillCatalog partnerSkillCatalog)
        {
            await mate.TakeBodyAwayAsync();
            var handle = mapInstance.EcsWorld.CreateMate((int)mate.MateTransportId, mate, mapInstance, x, y, 2);
            mate.Entity = new MateComponentBundle(handle, mapInstance.EcsWorld)
            {
                Morph = mate.Morph,
                Faction = owner.Faction,
                OwnerHandle = owner.Entity,
            };
            mate.TakeBackCards();
            await mate.AnnounceAsync(owner, mapInstance, partnerSkillCatalog);
        }

        public static async Task AnnounceAsync(this Mate mate, PlayerComponentBundle owner, MapInstance mapInstance,
            IPartnerSkillCatalog partnerSkillCatalog)
        {
            if (mate.Entity is not { } entity)
            {
                return;
            }

            await mate.ShowAsync(owner, mapInstance, partnerSkillCatalog);
            var skills = mate.SpecialistSkills(owner.Inventory, partnerSkillCatalog);
            if (skills.Count > 0)
            {
                await owner.ShowPartnerSkillBarAsync(entity, skills);
            }
        }

        // The client takes every skill of a new list as ready, so the ones still cooling down follow it.
        public static async Task ShowPartnerSkillBarAsync(this PlayerComponentBundle owner, MateComponentBundle partner,
            IReadOnlyList<SkillDto?> skills)
        {
            await owner.SendPacketAsync(skills.GeneratePski());
            var now = partner.World.Now;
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
                    Type = SkillCoolingDown,
                    SkillSlot = (byte)slot,
                    Maximum = cooldown,
                    Value = (short)(cooldown - left),
                });
            }
        }

        public static bool KeepsTeamAway(this PlayerComponentBundle owner) => owner.KeepsTeamAwayFrom(owner.MapInstance);

        // A rider's or a hidden player's team is off the map but keeps the cards it holds, and so does everyone's in a mini-raid.
        public static bool KeepsTeamAwayFrom(this PlayerComponentBundle owner, MapInstance? map) =>
            owner.IsVehicled || owner.Invisible || map?.Kind.KeepsTeamAway == true;

        public static Task WaitAwayAsync(this Mate mate, MapInstance mapInstance)
        {
            if (mate.Entity is { } entity)
            {
                mate.CardsHeldWhileWaiting = entity.BuffState()?.Values.ToList() ?? mate.CardsHeldWhileWaiting;
                var (maxHp, maxMp) = mate.OwnMaxima;
                mate.SurplusHeldWhileWaiting = (Math.Max(entity.Hp - maxHp, 0), Math.Max(entity.Mp - maxMp, 0));
            }

            return mate.DespawnAsync(mapInstance);
        }

        private static void TakeBackCards(this Mate mate)
        {
            if (mate.Entity is not { } entity || entity.BuffState() is not { } buffs || mate.CardsHeldWhileWaiting.Count == 0)
            {
                return;
            }

            // What a card does every few seconds did not happen while the mate was away, so none of it is owed.
            var now = entity.World.Now;
            foreach (var card in mate.CardsHeldWhileWaiting.Where(s => s.ExpiresAt > now))
            {
                buffs[card.CardId] = card with { PulsedUntil = now, AuraPulsedUntil = now };
            }

            mate.CardsHeldWhileWaiting = [];
            mate.ApplyLevelToEntity();
            entity.Hp = Math.Min(entity.Hp + mate.SurplusHeldWhileWaiting.Hp, entity.MaxHp);
            entity.Mp = Math.Min(entity.Mp + mate.SurplusHeldWhileWaiting.Mp, entity.MaxMp);
        }

        public static async Task DespawnAsync(this Mate mate, MapInstance mapInstance)
        {
            await mate.TakeBodyAwayAsync();
            if (mate.Entity is not { } entity)
            {
                return;
            }

            mate.StoreHealth();
            await mapInstance.SendPacketAsync(entity.GenerateOut());
            mapInstance.EcsWorld.DestroyEntity(entity.Entity);
            mate.Entity = null;
        }

        // The mate is gone for the map, but its body stays in sight.
        public static void Fall(this Mate mate, MapInstance mapInstance)
        {
            if (mate.Entity is not { } entity)
            {
                return;
            }

            mate.StoreHealth();
            mapInstance.EcsWorld.DestroyEntity(entity.Entity);
            mate.Entity = null;
            mate.Body = mapInstance;
        }

        public static async Task TakeBodyAwayAsync(this Mate mate)
        {
            if (mate.Body is not { } mapInstance)
            {
                return;
            }

            mate.Body = null;
            mate.BodyLeavesAt = null;
            await mapInstance.SendPacketAsync(new OutPacket { VisualType = VisualType.Npc, VisualId = mate.MateTransportId });
        }

        public static PstPacket GeneratePst(this Mate mate)
        {
            return new PstPacket
            {
                Type = VisualType.Npc,
                VisualId = mate.MateTransportId,
                GroupOrder = (int)mate.MateType,
                HpLeft = BarPercentages.PartyHp(mate.CurrentHp, mate.MaxHp),
                MpLeft = BarPercentages.Mp(mate.CurrentMp, mate.MaxMp),
                HpLoad = mate.CurrentHp,
                MpLoad = mate.CurrentMp,
                Race = 0,
                Gender = GenderType.Male,
                Morph = 0,
                Buffs = mate.Entity?.ShownBuffs() ?? mate.CardsHeldWhileWaiting.ShownBuffs()
            };
        }

        // Works out the mate's speed again and tells its owner whether it can move and strike.
        public static Task RefreshMovementAsync(this Mate mate, IGameEventDispatcher gameEvents) =>
            mate.Entity is { } entity
                ? gameEvents.RaiseAsync(new MovementConditionChangedEvent(entity))
                : Task.CompletedTask;

        public static string WireName(this Mate mate) => string.IsNullOrEmpty(mate.Name) ? NoNameGiven : mate.Name;

        private static ScnPacket.ScEquipmentDetails? Gear(this Mate mate, Inventory inventory, EquipmentType slot)
        {
            var pocket = mate.EquipmentPocket;
            var worn = pocket == null ? null : inventory.LoadBySlotAndType(slot, pocket.Value)?.ItemInstance;
            return worn is WearableInstance wearable
                ? new ScnPacket.ScEquipmentDetails
                {
                    ItemId = wearable.ItemVNum,
                    ItemRare = wearable.Rare,
                    ItemUpgrade = wearable.Upgrade
                }
                : null;
        }
    }
}
