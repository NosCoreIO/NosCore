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

namespace NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub
{
    public class FamilyHub(IFamilyExtensionService familyExtensionService,
        IFamilyProgressionService familyProgressionService, IFamilyRecordService familyRecordService,
        MasterClientList masterClientList, IClock clock) : IFamilyHub
    {
        public Task<FamilyExtensionPurchase> PurchaseExtensionAsync(long familyId, long characterId, short itemVNum) =>
            familyExtensionService.PurchaseAsync(familyId, characterId, itemVNum);

        public async Task AddExperienceAsync(long familyId, long characterId, string characterName, int experience, Instant earnedAt)
        {
            await ChannelsHaveReturnedAsync();
            await familyProgressionService.AddExperienceAsync(familyId, characterId, characterName, experience, earnedAt);
        }

        public async Task AdvanceQuestsAsync(long familyId, long? characterId, FamilyQuestObjective objective, int amount, int? parameter,
            Instant earnedAt)
        {
            await ChannelsHaveReturnedAsync();
            await familyProgressionService.AdvanceQuestsAsync(familyId, characterId, objective, amount, parameter, earnedAt);
        }

        public async Task AdvanceMembersQuestsAsync(long familyId, IReadOnlyList<long> characterIds, FamilyQuestObjective objective,
            int? parameter, Instant earnedAt)
        {
            await ChannelsHaveReturnedAsync();
            await familyProgressionService.AdvanceMembersQuestsAsync(familyId, characterIds, objective, parameter, earnedAt);
        }

        // Reports kept while the master was down are read as soon as it starts, before the channels that
        // have to show the family's new state are known again.
        private Task ChannelsHaveReturnedAsync() =>
            Task.Delay(masterClientList.ReturnTimeLeft(clock.GetCurrentInstant()).ToTimeSpan());

        public Task<long?> CreateAsync(string name, byte maxSize, long headId, IReadOnlyList<long> deputyIds) =>
            familyRecordService.CreateAsync(name, maxSize, headId, deputyIds);

        public Task<bool> DisbandAsync(long familyId, long headId) => familyRecordService.DisbandAsync(familyId, headId);

        public Task<FamilyMemberAddition> AddMemberAsync(long familyId, long inviterId, long characterId) =>
            familyRecordService.AddMemberAsync(familyId, inviterId, characterId);

        public Task<bool> RemoveMemberAsync(long familyId, long actorId, long characterId) =>
            familyRecordService.RemoveMemberAsync(familyId, actorId, characterId);

        public Task<bool> ChangeAsync(long familyId, long actorId, FamilyChange? family, IReadOnlyList<FamilyMemberChange> members) =>
            familyRecordService.ChangeAsync(familyId, actorId, family, members);
    }
}
