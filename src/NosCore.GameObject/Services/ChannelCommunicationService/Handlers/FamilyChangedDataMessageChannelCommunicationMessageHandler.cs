//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FactionService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Data.Enumerations.Family;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ChannelCommunicationService.Handlers
{
    public class FamilyChangedDataMessageChannelCommunicationMessageHandler(ISessionRegistry sessionRegistry,
            IFamilyService familyService,
            IFamilyManagementService familyManagementService,
            IBattleStatsProvider battleStatsProvider, IFactionService factionService)
        : ChannelCommunicationMessageHandler<FamilyChangedData>
    {
        public override async Task Handle(FamilyChangedData data)
        {
            var sessions = sessionRegistry.GetSessions(s => s.HasSelectedCharacter).ToList();
            var online = new Lazy<Task<IReadOnlySet<long>>>(familyManagementService.GetOnlineAsync);
            foreach (var session in sessions)
            {
                // A member who logs out while their update is under way must not cost the others theirs.
                try
                {
                    await UpdateAsync(session, data, online);
                }
                catch (InvalidOperationException) when (!session.HasPlayerEntity)
                {
                }
            }
        }

        private async Task UpdateAsync(ClientSession session, FamilyChangedData data, Lazy<Task<IReadOnlySet<long>>> online)
        {
            var character = session.Character;
            if (character.Family?.FamilyId != data.FamilyId && !data.CharacterIds.Contains(character.CharacterId))
            {
                return;
            }

            var bonuses = character.Family?.Bonuses ?? new Dictionary<FamilyBonus, byte>();
            var boost = character.Family?.AttackAndDefenceBoost ?? 0;
            character.Family = await familyService.GetFamilyAsync(character.CharacterId);
            var won = character.Family?.Bonuses ?? new Dictionary<FamilyBonus, byte>();
            var bonusesChanged = bonuses.Count != won.Count || bonuses.Except(won).Any();
            if (bonusesChanged || boost != (character.Family?.AttackAndDefenceBoost ?? 0))
            {
                await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
            }

            foreach (var contribution in data.Contributions.Where(s => s.CharacterId == character.CharacterId))
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.RecivedActionPoints, 4, (long)contribution.Experience));
            }

            if (character.Family != null)
            {
                await familyManagementService.SendMemberListAsync(session, await online.Value);
            }

            await factionService.FollowFamilyAsync(character, data.CharacterIds.Contains(character.CharacterId));

            if (data.JoinedCharacterName != null && character.Family != null)
            {
                await session.SendPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.JoinedFamily, 1, data.JoinedCharacterName));
            }

            if (data.TitledCharacterId == character.CharacterId && character.Family?.FamilyId == data.FamilyId)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FamilyHeadGiveTitle));
            }

            if (data.ReachedFamilyLevel is { } familyLevel && character.Family?.FamilyId == data.FamilyId)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FamilyLevelIncreased, 4, (long)familyLevel));
            }

            if (character.Family?.FamilyId == data.FamilyId && character.Family is { } family)
            {
                await SendUnlockedAchievementsAsync(session, family, data.CompletedQuestIds);
            }

            var membershipChanged = data.CharacterIds.Contains(character.CharacterId);
            if (!membershipChanged && data.ReachedFamilyLevel == null)
            {
                return;
            }

            // The history change that came with the join reached this session before it had the family.
            if (membershipChanged && character.Family != null)
            {
                await session.SendPacketAsync(new FhisStcPacket());
            }

            var gidx = character.GenerateGidx();
            var watchers = sessionRegistry.GetSessions(s => s.HasPlayerEntity && s.Character.MapInstanceId == character.MapInstanceId);
            await Task.WhenAll(watchers.Select(watcher => watcher.SendPacketAsync(gidx)));
        }

        private async Task SendUnlockedAchievementsAsync(ClientSession session, Family family, List<short> completedQuestIds)
        {
            foreach (var quest in family.Quests)
            {
                if (quest.Quest.Kind != FamilyQuestKind.Achievement || !completedQuestIds.Contains(quest.Quest.QuestId))
                {
                    continue;
                }

                await session.SendPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.FamilyUnlockAchievement,
                    5, family.Name, (long)quest.Quest.NameItemVNum));
            }
        }
    }
}