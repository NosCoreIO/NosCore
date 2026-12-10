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
using NosCore.GameObject.Services.FamilyService;
using NosCore.Data.Enumerations.Family;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ChannelCommunicationService.Handlers
{
    public class FamilyChangedDataMessageChannelCommunicationMessageHandler(ISessionRegistry sessionRegistry,
            IFamilyService familyService,
            IFamilyManagementService familyManagementService, IVitalityService vitalityService,
            IBattleStatsProvider battleStatsProvider)
        : ChannelCommunicationMessageHandler<FamilyChangedData>
    {
        public override async Task Handle(FamilyChangedData data)
        {
            var sessions = sessionRegistry.GetSessions(s => s.HasSelectedCharacter).ToList();
            foreach (var session in sessions)
            {
                // A member who logs out while their update is under way must not cost the others theirs.
                try
                {
                    await UpdateAsync(session, data);
                }
                catch (InvalidOperationException) when (!session.HasPlayerEntity)
                {
                }
            }
        }

        private async Task UpdateAsync(ClientSession session, FamilyChangedData data)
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
            if (bonusesChanged)
            {
                // A won or lost bonus can change the maximum HP and MP.
                await vitalityService.RefreshAndNotifyAsync(character);
            }

            if (bonusesChanged || boost != (character.Family?.AttackAndDefenceBoost ?? 0))
            {
                await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
            }
            await familyManagementService.SendMemberListAsync(session);
            await character.FollowFamilyFactionAsync(data.CharacterIds.Contains(character.CharacterId));

            if (data.JoinedCharacterName != null && character.Family != null)
            {
                await session.SendPacketAsync(new Msgi2Packet
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.JoinedFamily,
                    ArgumentType = 1,
                    Game18NArguments = { data.JoinedCharacterName }
                });
            }

            if (data.ReachedFamilyLevel is { } familyLevel && character.Family?.FamilyId == data.FamilyId)
            {
                await session.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.FamilyLevelIncreased,
                    ArgumentType = 4,
                    Game18NArguments = { (long)familyLevel }
                });
            }

            if (character.Family?.FamilyId == data.FamilyId && character.Family is { } family)
            {
                await SendUnlockedAchievementsAsync(session, family, data.CompletedQuestIds);
            }

            if (!data.CharacterIds.Contains(character.CharacterId))
            {
                return;
            }

            // The history change that came with the join reached this session before it had the family.
            if (character.Family != null)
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

                await session.SendPacketAsync(new Msgi2Packet
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.FamilyUnlockAchievement,
                    ArgumentType = 5,
                    Game18NArguments = { family.Name, (long)quest.Quest.NameItemVNum }
                });
            }
        }
    }
}