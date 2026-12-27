//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;

namespace NosCore.GameObject.InterChannelCommunication.Messages
{
    /// <summary>What a member's own part in one of the day's family missions earned them.</summary>
    public record MissionContribution(long CharacterId, int Experience);

    public class FamilyChangedData : IOrderedMessage
    {
        public long FamilyId { get; set; }

        /// <summary>The characters who joined, left or changed rank; everyone else in the family only needs a refresh.</summary>
        public List<long> CharacterIds { get; set; } = new();

        public string? JoinedCharacterName { get; set; }

        public byte? ReachedFamilyLevel { get; set; }

        public long? TitledCharacterId { get; set; }

        /// <summary>The item vnums that name the achievements just unlocked, which every player hears of.</summary>
        public List<short> UnlockedAchievements { get; set; } = new();

        /// <summary>Known with an unlocked achievement only.</summary>
        public string? FamilyName { get; set; }

        public List<MissionContribution> Contributions { get; set; } = new();

        public string Subject => $"family:{FamilyId}";

        public Guid Id { get; set; } = Guid.NewGuid();
    }
}
