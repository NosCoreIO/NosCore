//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using System;
using System.Linq;
using System.Threading.Tasks;
using static NosCore.GameObject.Services.RaidService.RaidPackets;
using ReinvitePacket = NosCore.Packets.ServerPackets.Event.ReinvitePacket;
using ReinviteRequestPacket = NosCore.Packets.ClientPackets.Event.ReinvitePacket;

namespace NosCore.GameObject.Services.RaidService
{
    public interface IRaidTeamService
    {
        Task OpenAsync(ClientSession leader, InventoryItemInstance seal);

        Task InviteAsync(ClientSession leader, long characterId);

        Task JoinAsync(ClientSession joiner, long leaderId);

        // Puts the joiner in the leader's team when admitted says the team takes them.
        Task AdmitAsync(ClientSession joiner, ClientSession leader, Func<Group, bool> admitted);

        Task ReinviteAsync(ClientSession leader);

        Task LeaveAsync(ClientSession member);

        // The leader is asked first; the kick happens on their yes.
        Task KickAsync(ClientSession leader, long characterId, bool confirmed);

        Task DisbandAsync(ClientSession leader);

        Task DisconnectAsync(ClientSession member);

        // Takes the member out of that team only. False when they were no longer in it.
        Task<bool> RemoveAsync(ClientSession member, Group team, Game18NConstString told, bool online);

        // Takes a member out of a team whose run is over, with nothing said. False when they were no longer in it.
        Task<bool> ReleaseAsync(ClientSession member, Group team);

        Task DissolveAsync(Group team, Game18NConstString? told);
    }

    public sealed class RaidTeamService(IScriptedInstanceService scriptedInstanceService, ISessionRegistry sessionRegistry,
            ISessionGroupFactory sessionGroupFactory, IIdService<Group> groupIdService, IRaidTeamBroadcastService teamBroadcast,
            IItemCatalog itemCatalog, IBlacklistCacheService blacklistCache, IRaidWinService raidWins, IEngagementService engagements)
        : IRaidTeamService
    {
        public async Task OpenAsync(ClientSession leader, InventoryItemInstance seal)
        {
            var character = leader.Character;
            if (character.Group.Raid != null && OpenRefusal(character) is { } inRaid)
            {
                await RefuseSealAsync(leader, inRaid);
                return;
            }

            var hardcore = seal.ItemInstance.Item.IsHardcoreRaidSeal;
            var raid = await scriptedInstanceService.GetRaidBySealAsync(hardcore ? NormalSealOf(seal.ItemInstance.Item) : seal.ItemInstance.ItemVNum);
            if (raid == null)
            {
                await MessageAsync(leader, Game18NConstString.RaidDoesNotExist);
                return;
            }

            if (RaidRules.WornRefusal(raid, character) is { } unequipped)
            {
                await MessageAsync(leader, unequipped);
                return;
            }

            if (raid.Definition is { } limited && await raidWins.RefuseSpentMembersAsync([leader], limited))
            {
                return;
            }

            Game18NConstString? refusal;
            using (await Group.MembershipLock.AcquireAsync())
            {
                refusal = OpenRefusal(character);
                if (refusal == null)
                {
                    if (!character.Inventory.TryConsume(seal, 1))
                    {
                        return;
                    }

                    character.Group.LeaveGroup(character);
                    var team = new Group(GroupType.Team, sessionGroupFactory)
                    {
                        GroupId = groupIdService.GetNextId(),
                        Raid = raid,
                        IsHardcore = hardcore
                    };
                    groupIdService.Items[team.GroupId] = team;
                    character.JoinGroup(team);
                }
            }

            if (refusal != null)
            {
                await RefuseSealAsync(leader, refusal.Value);
                return;
            }

            await leader.SendPacketsAsync(TeamPackets(raid, character.CharacterId));
            await teamBroadcast.RefreshAsync(character.Group);
            await leader.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.YouAreRaidLeader));
            await MessageAsync(leader, Game18NConstString.YouAreRaidLeader);
            await leader.SendPacketAsync(character.Inventory.LoadBySlotAndType(seal.Slot, seal.Type)
                .GeneratePocketChange(seal.Type.ToPocketType(), seal.Slot));
            if (character.HasWonRaid)
            {
                await leader.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = new ReinviteRequestPacket(),
                    Question = Game18NConstString.DoYouWantToInviteThe
                });
            }

            await WarnAboveLevelAsync(leader, character.Group, raid);
        }

        private Game18NConstString? OpenRefusal(PlayerComponentBundle character) =>
            character.Group.Raid != null && character.Group.LeaderId == character.CharacterId
                ? Game18NConstString.AlreadyRaidLeader
                : BusyRefusal(character, Undertaking.OpenRaidTeam);

        private Game18NConstString? BusyRefusal(PlayerComponentBundle character, Undertaking undertaking) =>
            engagements.RefusalFor(character, undertaking) is { } refusal ? refusal.Line ?? Game18NConstString.CannotJoinParty : null;

        private static Task RefuseSealAsync(ClientSession session, Game18NConstString refusal) =>
            session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Green, refusal));

        // The client remembers its last team and invites each member itself once told to.
        public Task ReinviteAsync(ClientSession leader)
        {
            var team = leader.Character.Group;
            return team.Raid == null || team.RaidRun != null || team.LeaderId != leader.Character.CharacterId
                ? Task.CompletedTask
                : leader.SendPacketAsync(new ReinvitePacket());
        }

        // A hardcore seal names its raid by the same number as the raid's own seal.
        private short NormalSealOf(ItemDto hardcoreSeal) =>
            itemCatalog.GetItemsWithEffect(ItemEffectType.RaidSeal)
                .FirstOrDefault(s => !s.IsHardcoreRaidSeal && s.EffectValue == hardcoreSeal.EffectValue)?.VNum ?? hardcoreSeal.VNum;

        public async Task InviteAsync(ClientSession leader, long characterId)
        {
            var team = leader.Character.Group;
            if (team.Raid == null || team.LeaderId != leader.Character.CharacterId
                || characterId == leader.Character.CharacterId)
            {
                return;
            }

            if (await blacklistCache.IsBlacklistedEitherWayAsync(leader.Character.CharacterId, characterId))
            {
                await leader.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.AlreadyBlacklisted));
                return;
            }

            var target = sessionRegistry.GetSessionByCharacterId(characterId);
            if (target is not { HasPlayerEntity: true })
            {
                return;
            }

            var refusal = RaidRules.TeamRefusal(team) ?? BusyRefusal(target.Character, Undertaking.BeInvitedToRaidTeam);
            if (refusal != null)
            {
                await leader.SendPacketAsync(leader.Character.GenerateSayi(SayColorType.Yellow, refusal.Value));
                return;
            }

            if (target.Character.GroupRequestBlocked)
            {
                await leader.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.TargetGroupBlocked));
                return;
            }

            team.Invited.TryAdd(characterId, 0);
            await target.SendPacketAsync(new Qnai2Packet
            {
                YesPacket = new RdPacket { Type = RdPacketType.Join, CharacterId = leader.Character.CharacterId, Parameter = 1 },
                Question = Game18NConstString.AskJoinToTeam,
                ArgumentType = 1,
                Game18NArguments = { leader.Character.Name }
            });
        }

        public async Task JoinAsync(ClientSession joiner, long leaderId)
        {
            var leader = sessionRegistry.GetSessionByCharacterId(leaderId);
            if (leader is not { HasPlayerEntity: true })
            {
                return;
            }

            await AdmitAsync(joiner, leader, team => team.Invited.TryRemove(joiner.Character.CharacterId, out _));
        }

        public async Task AdmitAsync(ClientSession joiner, ClientSession leader, Func<Group, bool> admitted)
        {
            var character = joiner.Character;
            var leaderId = leader.Character.CharacterId;
            Group team;
            Game18NConstString? refusal;
            using (await Group.MembershipLock.AcquireAsync())
            {
                team = leader.Character.Group;
                if (team.LeaderId != leaderId || !admitted(team))
                {
                    return;
                }

                refusal = team.Raid == null ? Game18NConstString.RaidDoesNotExist
                    : RaidRules.TeamRefusal(team) ?? BusyRefusal(character, Undertaking.JoinRaidTeam) ?? RaidRules.WornRefusal(team.Raid, character);
                if (refusal == null)
                {
                    character.Group.LeaveGroup(character);
                    character.JoinGroup(team);
                }
            }

            if (refusal != null)
            {
                await (refusal == Game18NConstString.AlreadyMemberOfAnotherTeam
                    ? joiner.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, refusal.Value))
                    : MessageAsync(joiner, refusal.Value));
                return;
            }

            if (team.Raid?.Definition is { } joined)
            {
                await raidWins.TellWinsLeftAsync(joiner.Character, joined, SayColorType.Red);
            }

            await joiner.SendPacketAsync(character.GenerateSayi2(SayColorType.Yellow, Game18NConstString.JoinedToTeam, 1, leader.Character.Name));
            await joiner.SendPacketsAsync(TeamPackets(team.Raid, team.LeaderId ?? leaderId));
            await teamBroadcast.TellLeaderAsync(team, Game18NConstString.PlayerJoinedToTeam, character.Name);
            await teamBroadcast.RefreshAsync(team);
            if (team.Raid is { } raid)
            {
                await WarnAboveLevelAsync(joiner, team, raid);
            }
        }

        // An overlevelled member may still run the raid, but is told up front that the win gives them no box, and
        // the team that it brings them no life.
        private async Task WarnAboveLevelAsync(ClientSession member, Group team, ScriptedInstance raid)
        {
            if (!RaidRules.IsAboveLevel(member.Character, raid))
            {
                return;
            }

            await member.SendPacketAsync(member.Character.GenerateSayi(SayColorType.Yellow,
                Game18NConstString.PlayerLevelDoesNotMatchRaidRequirementsToReceiveBox));
            await teamBroadcast.ChatAsync(team, member.Character.CharacterId,
                Game18NConstString.PlayerLevelDoesNotMatchRaidRequirementsToReceiveReward, member.Character.Name);
        }

        public async Task LeaveAsync(ClientSession member)
        {
            var team = member.Character.Group;
            if (team.Raid == null)
            {
                return;
            }

            if (await RemoveAsync(member, team, Game18NConstString.PlayerHasLeftTeam, true)
                && team.RaidRun is { EndState: null, Host: RaidRunHost host } run)
            {
                await host.LeftAsync(run);
            }
        }

        public async Task DisconnectAsync(ClientSession member)
        {
            if (!member.HasPlayerEntity)
            {
                await DropGoneAsync(member);
                return;
            }

            try
            {
                var team = member.Character.Group;
                if (team.Raid != null && await RemoveAsync(member, team, Game18NConstString.PlayerHasLeftTeam, false))
                {
                    await DisconnectedFromRunAsync(team, member.Player.SelectedCharacterId);
                }
            }
            catch (InvalidOperationException) when (!member.HasPlayerEntity)
            {
                await DropGoneAsync(member);
            }
        }

        // The last player out of a raid tears its maps down, and with them the entity of a member
        // still on the way out, so that member can only be found by id.
        private async Task DropGoneAsync(ClientSession member)
        {
            var characterId = member.Player.SelectedCharacterId;
            foreach (var team in groupIdService.Items.Values.Where(t => t.Raid != null && t.IsMember(characterId)).ToList())
            {
                var wasLeader = await OffMapAsync(async () =>
                {
                    using (await Group.MembershipLock.AcquireAsync())
                    {
                        var leading = team.LeaderId == characterId;
                        return team.Forget(characterId, member.Channel) ? leading : (bool?)null;
                    }
                });
                if (wasLeader is not { } leading)
                {
                    continue;
                }

                if (team.Count == 0)
                {
                    groupIdService.Items.TryRemove(team.GroupId, out _);
                    continue;
                }

                if (leading)
                {
                    team.Invited.Clear();
                    await AnnounceNewLeaderAsync(team);
                }

                await teamBroadcast.RefreshAsync(team);
                await DisconnectedFromRunAsync(team, characterId);
            }
        }

        private async Task AnnounceNewLeaderAsync(Group team)
        {
            if (team.LeaderId is { } newLeaderId
                && teamBroadcast.Members(team).WherePlayer(p => p.CharacterId == newLeaderId).FirstOrDefault() is { } newLeader)
            {
                await teamBroadcast.AnnounceAsync(team, null, Game18NConstString.PlayerBecameNewRaidLeader, newLeader.Character.Name);
                await teamBroadcast.BroadcastAsync(team, TeamState(team.Raid, Leader, newLeaderId));
            }
        }

        private static Task DisconnectedFromRunAsync(Group team, long characterId) =>
            team.RaidRun is { EndState: null, Host: RaidRunHost host } run
                ? host.DisconnectedAsync(run, characterId)
                : Task.CompletedTask;

        public async Task KickAsync(ClientSession leader, long characterId, bool confirmed)
        {
            var team = leader.Character.Group;
            if (team.Raid == null || team.RaidRun != null || team.LeaderId != leader.Character.CharacterId
                || characterId == leader.Character.CharacterId || !team.IsMember(characterId))
            {
                return;
            }

            var target = sessionRegistry.GetSessionByCharacterId(characterId);
            if (target is not { HasPlayerEntity: true })
            {
                return;
            }

            if (!confirmed)
            {
                await leader.SendPacketAsync(new Qnai2Packet
                {
                    YesPacket = new RdPacket { Type = RdPacketType.Kick, CharacterId = characterId, Parameter = 1 },
                    Question = Game18NConstString.AskKickPlayerFromTeam,
                    ArgumentType = 1,
                    Game18NArguments = { target.Character.Name }
                });
                return;
            }

            if (await RemoveAsync(target, team, Game18NConstString.PlayerKickedFromTeam, true))
            {
                await MessageAsync(target, Game18NConstString.YouKickedFromTeam);
            }
        }

        public async Task DisbandAsync(ClientSession leader)
        {
            var team = leader.Character.Group;
            if (team.Raid == null || team.RaidRun != null || team.LeaderId != leader.Character.CharacterId)
            {
                return;
            }

            if (team.Listed)
            {
                team.Listed = false;
                await leader.SendPacketAsync(RaidBoard(RlPacketType.WantToUnregister, groupIdService.Items.Values, sessionRegistry));
                await leader.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.RemovedFromRaidList));
            }

            await DissolveAsync(team, Game18NConstString.TeamDisbanded);
        }

        // Only that team, so a decision made before an await cannot reach a team they have moved to since.
        public async Task<bool> RemoveAsync(ClientSession member, Group team, Game18NConstString told, bool online)
        {
            var character = member.Character;
            var (characterId, name) = (character.CharacterId, character.Name);
            var removed = await OffMapAsync(async () =>
            {
                using (await Group.MembershipLock.AcquireAsync())
                {
                    if (!ReferenceEquals(character.Group, team) || !team.IsMember(characterId))
                    {
                        return ((ScriptedInstanceRun? Run, bool WasLeader)?)null;
                    }

                    var wasLeader = team.LeaderId == characterId;
                    var run = team.RaidRun;
                    character.LeaveGroup(sessionGroupFactory);
                    if (wasLeader)
                    {
                        team.Invited.Clear();
                    }

                    return (run, wasLeader);
                }
            });
            if (removed is not { } done)
            {
                return false;
            }

            var (run, wasLeader) = done;

            if (team.Count == 0)
            {
                groupIdService.Items.TryRemove(team.GroupId, out _);
            }

            if (online)
            {
                await member.SendPacketsAsync(LeftTeamPackets(team.Raid));
            }

            if (told == Game18NConstString.PlayerKickedFromTeam)
            {
                await teamBroadcast.TellLeaderAsync(team, told, name);
            }
            else if (told != Game18NConstString.PlayerHasLeftTeam)
            {
                await teamBroadcast.TellAsync(team, characterId, told, name);
            }
            else if (wasLeader)
            {
                await teamBroadcast.AnnounceAsync(team, characterId, Game18NConstString.LeaderLeftTeam2, name);
            }
            else if (!online)
            {
                await teamBroadcast.TellAsync(team, characterId, Game18NConstString.PlayerLeftTeam2, name);
            }
            else if (run != null)
            {
                await teamBroadcast.TellLeaderAsync(team, Game18NConstString.PlayerLeftTeam1, name);
            }
            else
            {
                await teamBroadcast.TellLeaderAsync(team, told, name);
            }

            if (wasLeader)
            {
                await AnnounceNewLeaderAsync(team);
            }

            await teamBroadcast.RefreshAsync(team);

            if (run != null && online && scriptedInstanceService.GetRun(character.MapInstance.MapInstanceId) == run)
            {
                await member.SendPacketAsync(new EventPacket { Type = EventPacketType.ClearTimeSpaceUI });
                // No longer in the team, so the run only sends them home.
                await run.Host.ReturnAsync(member);
            }

            return true;
        }

        public Task<bool> ReleaseAsync(ClientSession member, Group team)
        {
            var character = member.Character;
            return OffMapAsync(async () =>
            {
                using (await Group.MembershipLock.AcquireAsync())
                {
                    if (!ReferenceEquals(character.Group, team) || !team.IsMember(character.CharacterId))
                    {
                        return false;
                    }

                    character.LeaveGroup(sessionGroupFactory);
                    if (team.Count == 0)
                    {
                        team.Invited.Clear();
                        groupIdService.Items.TryRemove(team.GroupId, out _);
                    }

                    return true;
                }
            });
        }

        public async Task DissolveAsync(Group team, Game18NConstString? told)
        {
            var members = await OffMapAsync(async () =>
            {
                using (await Group.MembershipLock.AcquireAsync())
                {
                    var left = teamBroadcast.Members(team).ToList();
                    await left.ForEachPlayerAsync((_, member) =>
                    {
                        member.LeaveGroup(sessionGroupFactory);
                        return Task.CompletedTask;
                    });

                    team.Clear();
                    team.Invited.Clear();
                    team.Listed = false;
                    groupIdService.Items.TryRemove(team.GroupId, out _);
                    return left;
                }
            });

            await members.ForEachPlayerAsync(async (member, character) =>
            {
                await member.SendPacketsAsync(LeftTeamPackets(team.Raid));
                if (told != null)
                {
                    await member.SendPacketAsync(character.GenerateSayi(SayColorType.Red, told.Value));
                }
            });
        }

        // Leaving a team writes the group of members who can stand on other maps, which a map's work may not do,
        // so a packet handler gives its own map back for the change.
        private static Task<T> OffMapAsync<T>(Func<Task<T>> change) => MapExecutor.StepAwayAsync(change);
    }
}
