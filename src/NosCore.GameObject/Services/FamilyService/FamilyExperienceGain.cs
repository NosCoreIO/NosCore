//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.InterChannelCommunication.Messages;

namespace NosCore.GameObject.Services.FamilyService
{
    public record FamilyExperienceGain(byte FamilyLevel, bool LeveledUp)
    {
        public IReadOnlyList<short> CompletedQuestIds { get; init; } = [];

        public IReadOnlyList<MissionContribution> Contributions { get; init; } = [];
    }
}
