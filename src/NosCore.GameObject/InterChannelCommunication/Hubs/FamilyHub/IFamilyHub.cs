//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Family;
using NosCore.GameObject.Services.FamilyService;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;

[MasterHub]

public interface IFamilyHub
{
    Task<FamilyExtensionPurchase> PurchaseExtensionAsync(long familyId, long characterId, short itemVNum);

    [Report]
    Task AddExperienceAsync(long familyId, long characterId, string characterName, int experience, Occurrence earned);

    [Report]
    Task AdvanceQuestsAsync(long familyId, long? characterId, FamilyQuestObjective objective, int amount, int? parameter, Occurrence earned);

    [Report]
    Task AdvanceMembersQuestsAsync(long familyId, IReadOnlyList<long> characterIds, FamilyQuestObjective objective, int? parameter,
        Occurrence earned);

    Task<long?> CreateAsync(string name, byte maxSize, long headId, IReadOnlyList<long> deputyIds);

    Task<bool> DisbandAsync(long familyId, long headId);

    Task<FamilyMemberAddition> AddMemberAsync(long familyId, long inviterId, long characterId);

    Task<bool> RemoveMemberAsync(long familyId, long actorId, long characterId);

    Task<bool> ChangeAsync(long familyId, long actorId, FamilyChange? family, IReadOnlyList<FamilyMemberChange> members);
}
