//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    public class Mate : MateDto
    {
        public required NpcMonsterDto NpcMonster { get; set; }

        public long MateTransportId { get; set; }

        public byte PetSlot { get; set; }

        /// <summary>The mate's ECS entity while it is out, null while it is not.</summary>
        public Ecs.MateComponentBundle? Entity { get; set; }

        /// <summary>
        /// The worn partner specialist's morph while the partner is transformed into it. Held here rather than
        /// on the entity, which is gone while the partner is off the map.
        /// </summary>
        public short? SpecialistMorph { get; set; }

        /// <summary>The worn card's name, shown above the partner while it is transformed.</summary>
        public Game18NConstString SpecialistName { get; set; }

        /// <summary>What the worn card adds to the partner's speed while it is transformed.</summary>
        public byte SpecialistSpeed { get; set; }

        public short Morph => SpecialistMorph ?? (Skin != 0 ? Skin : (short)-1);

        public NoscorePocketType? EquipmentPocket =>
            MateType == MateType.Partner && PetSlot < MateSlotExtensions.MaxPartnerSlots
                ? (NoscorePocketType)((byte)NoscorePocketType.FirstPartnerInventory + PetSlot)
                : null;

        public Instant SpecialistCooldownEndsAt { get; set; }

        /// <summary>When each of the mate's skills can be used again. Held here so leaving the map does not end a cooldown.</summary>
        public Dictionary<short, Instant> SkillsReadyAt { get; } = new();

        /// <summary>The cards the mate held when its owner mounted, back on its entity once it is.</summary>
        public IReadOnlyList<BuffInstance> CardsHeldWhileWaiting { get; set; } = [];

        /// <summary>What those cards let it hold above its own maxima.</summary>
        public (int Hp, int Mp) SurplusHeldWhileWaiting { get; set; }

        /// <summary>Set while the mate is dead and waiting to come back to its owner.</summary>
        public Instant? RevivesAt { get; set; }

        /// <summary>The map its body lies on after it fell.</summary>
        public MapInstance? Body { get; set; }

        /// <summary>When the body goes ahead of the revival; null leaves it there until then.</summary>
        public Instant? BodyLeavesAt { get; set; }

        /// <summary>The percentage of its HP the mate stands up with.</summary>
        public int RevivalHealth { get; set; } = 100;

        public MateState State => !IsTeamMember ? MateState.Home
            : RevivesAt == null ? MateState.WithOwner
            : MateState.Recovering;

        public Instant NextLoyaltyChangeAt { get; set; }

        /// <summary>What its level alone gives, set on load and on level-up: <see cref="MaxHp"/> is what it can have.</summary>
        public int LevelMaxHp { get; set; }

        /// <inheritdoc cref="LevelMaxHp" />
        public int LevelMaxMp { get; set; }

        /// <summary>What the owner's family adds to its maximum HP, on top of everything else.</summary>
        public int FamilyHpPercent { get; set; }

        // While the mate is out its entity holds the live health; the mate keeps it while it is not.
        public int CurrentHp => Entity?.Hp ?? Hp;

        public int CurrentMp => Entity?.Mp ?? Mp;

        // The cards the mate holds move the maxima of its entity; its own are those of its level and its gear.
        public (int Hp, int Mp) OwnMaxima => MateVitalityService.MaximaOf(this, []);

        public int MaxHp => Entity?.MaxHp ?? OwnMaxima.Hp;

        public int MaxMp => Entity?.MaxMp ?? OwnMaxima.Mp;

        public long XpLoad { get; set; }

        /// <summary>What the gear it wears right now does, on the map or off it. Required, so that no mate is made without.</summary>
        public required Func<Mate, IEnumerable<BCardDto>> GearEffects { private get; init; }

        public IEnumerable<BCardDto> GearBCards => GearEffects(this);

        /// <summary>Attack, defence and dodge at the mate's level, set with <see cref="LevelMaxHp"/>.</summary>
        public short DamageMinimum { get; set; }

        /// <inheritdoc cref="DamageMinimum" />
        public short DamageMaximum { get; set; }

        /// <inheritdoc cref="DamageMinimum" />
        public short Concentrate { get; set; }

        /// <inheritdoc cref="DamageMinimum" />
        public byte CriticalChance { get; set; }

        /// <inheritdoc cref="DamageMinimum" />
        public short CriticalRate { get; set; }

        /// <inheritdoc cref="DamageMinimum" />
        public short CloseDefence { get; set; }

        /// <inheritdoc cref="DamageMinimum" />
        public short DistanceDefence { get; set; }

        /// <inheritdoc cref="DamageMinimum" />
        public short MagicDefence { get; set; }

        /// <inheritdoc cref="DamageMinimum" />
        public short Dodge { get; set; }
    }
}
