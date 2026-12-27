//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.FamilyService
{
    public class Family : FamilyDto
    {
        private const int MaxAssistants = 2;
        private const int MaxManagers = 3;

        public IReadOnlyList<FamilyCharacterDto> Members { get; set; } = [];

        public IReadOnlyList<FamilyQuestStatus> Quests { get; set; } = [];

        // The items of the upgrades and bonuses in force, for the Rewards tab of the missions window.
        public IReadOnlyList<short> ActiveRewards { get; set; } = [];

        /// <summary>Each bonus line won from the quests, at its highest level.</summary>
        public IReadOnlyDictionary<FamilyBonus, byte> Bonuses { get; set; } = new Dictionary<FamilyBonus, byte>();

        /// <summary>What those bonuses do for every member.</summary>
        public IReadOnlyList<BCardDto> BonusBCards { get; set; } = [];

        /// <summary>How much less teleporters and ships charge members, from the shop's boost line.</summary>
        public short TeleportCostReductionPercent { get; set; }

        /// <summary>How much more food and snacks restore for members, from the shop's boost line.</summary>
        public short FoodRecoveryPercent { get; set; }

        /// <summary>How much more potions restore for members, from the shop's boost line.</summary>
        public short PotionRecoveryPercent { get; set; }

        /// <summary>What the bonuses do for the members' NosMates.</summary>
        public IReadOnlyList<BCardDto> MateBonusBCards { get; set; } = [];

        public int MateHpPercent => MateBonusBCards.Where(c => c.Effect() == BCardEffect.MaxHpmpIncreasesMaximumHp).Sum(c => c.FirstData);

        /// <summary>The head's name, kept here because the head is usually offline.</summary>
        public string HeadCharacterName { get; set; } = string.Empty;

        /// <summary>Not in the member list means Member: the packet cannot say "none".</summary>
        public FamilyAuthority AuthorityOf(long characterId) =>
            Members.FirstOrDefault(s => s.CharacterId == characterId)?.Authority
            ?? FamilyAuthority.Member;

        public bool CanInvite(long characterId) => AuthorityOf(characterId) switch
        {
            FamilyAuthority.Head or FamilyAuthority.Assistant => true,
            FamilyAuthority.Manager => ManagerCanInvite,
            _ => false
        };

        public bool CanNotice(long characterId) => AuthorityOf(characterId) switch
        {
            FamilyAuthority.Head or FamilyAuthority.Assistant => true,
            FamilyAuthority.Manager => ManagerCanNotice,
            _ => false
        };

        /// <summary>A lower value is a higher rank: nobody dismisses the head, their own rank or above.</summary>
        public bool CanDismiss(long actorId, long targetId)
        {
            var target = Members.FirstOrDefault(s => s.CharacterId == targetId);
            return target != null && AuthorityOf(actorId) is FamilyAuthority.Head or FamilyAuthority.Assistant
                && target.Authority > AuthorityOf(actorId);
        }

        public FamilyAuthorityChange CheckAuthorityChange(long actorId, long targetId, FamilyAuthority authority)
        {
            var membership = Members.FirstOrDefault(s => s.CharacterId == targetId);
            if (membership == null)
            {
                return FamilyAuthorityChange.NotInFamily;
            }

            var actorAuthority = Members.FirstOrDefault(s => s.CharacterId == actorId)?.Authority;
            if (actorAuthority is not (FamilyAuthority.Head or FamilyAuthority.Assistant)
                || targetId == actorId || membership.Authority == FamilyAuthority.Head)
            {
                return FamilyAuthorityChange.NotAuthorized;
            }

            switch (authority)
            {
                case FamilyAuthority.Head when actorAuthority != FamilyAuthority.Head:
                case FamilyAuthority.Assistant when actorAuthority != FamilyAuthority.Head:
                    return FamilyAuthorityChange.NotAuthorized;
                case FamilyAuthority.Head when membership.Authority != FamilyAuthority.Assistant:
                    return FamilyAuthorityChange.OnlyAssistantCanBecomeHead;
                case FamilyAuthority.Assistant when membership.Authority == FamilyAuthority.Assistant
                    || Members.Count(s => s.Authority == FamilyAuthority.Assistant) >= MaxAssistants:
                    return FamilyAuthorityChange.TooManyAssistants;
                case FamilyAuthority.Manager or FamilyAuthority.Member
                    when membership.Authority == FamilyAuthority.Assistant && actorAuthority != FamilyAuthority.Head:
                    return FamilyAuthorityChange.NotAuthorized;
                case FamilyAuthority.Manager when membership.Authority != FamilyAuthority.Manager
                    && Members.Count(s => s.Authority == FamilyAuthority.Manager) >= MaxManagers:
                    return FamilyAuthorityChange.TooManyManagers;
            }

            return FamilyAuthorityChange.Changed;
        }

        public bool CanGetHistory(long characterId) => AuthorityOf(characterId) switch
        {
            FamilyAuthority.Head or FamilyAuthority.Assistant => true,
            FamilyAuthority.Manager => ManagerCanGetHistory,
            _ => MemberCanGetHistory
        };
    }
}
