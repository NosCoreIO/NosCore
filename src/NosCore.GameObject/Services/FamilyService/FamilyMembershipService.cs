//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService
{
    public class FamilyMembershipService(ISessionRegistry sessionRegistry, IBlacklistCacheService blacklistCache, IClock clock,
            IFamilyService familyService, IPubSubHub pubSubHub, IFamilyLogService familyLogService, IPenaltyService penaltyService)
        : IFamilyMembershipService
    {
        // The yes answer is the command itself, so it only counts while the question can still be open.
        private static readonly Duration LeaveAnswerTime = Duration.FromSeconds(30);

        public async Task InviteAsync(ClientSession session, string? characterName)
        {
            var family = session.Character.Family;
            if (family == null || string.IsNullOrWhiteSpace(characterName))
            {
                return;
            }

            if (!family.CanInvite(session.Character.CharacterId))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotAuthorizedToAcceptFamily));
                return;
            }

            if (session.Character.MapInstance is { IsAct4: true })
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CannotInviteInFamilyInGlacernon));
                return;
            }

            if (!sessionRegistry.TryGetCharacterNamed(characterName, session.Account.Language, out var target)
                || target.CharacterId == session.Character.CharacterId)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.CanNotFind, 1, characterName));
                return;
            }

            if (await blacklistCache.IsBlacklistedEitherWayAsync(session.Character.VisualId, target.CharacterId))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.AlreadyBlacklisted));
                return;
            }

            if (target.FamilyRequestBlocked)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerFamilyBlocked));
                return;
            }

            if (family.Members.Count >= family.MaxSize)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FamilyReachedMaxCapacity));
                return;
            }

            if (target.Family != null)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(target.Family.FamilyId == session.Character.Family?.FamilyId
                    ? Game18NConstString.PlayerAlreadyInFamily
                    : Game18NConstString.PlayerAlreadyInAnotherFamily));
                return;
            }

            if (await familyService.IsWaitingAsync(target.CharacterId))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerCanNotJoinFamilyYet));
                return;
            }

            if (!await session.Character.TryStartInviteAsync(InviteType.Family, target.CharacterId, clock))
            {
                return;
            }

            session.Character.FamilyRequestCharacterIds[target.CharacterId] = family.FamilyId;
            await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.YouInvitedToGroup, 1, target.Name));
            await target.SendPacketAsync(new Dlgi2Packet
            {
                YesPacket = new JoinFamilyPacket { Type = FamilyInviteAnswerType.Accept, CharacterId = session.Character.CharacterId },
                NoPacket = new JoinFamilyPacket { Type = FamilyInviteAnswerType.Decline, CharacterId = session.Character.CharacterId },
                Question = Game18NConstString.AskMemberFamily,
                ArgumentType = 1,
                Game18NArguments = { family.Name }
            });
        }

        public async Task AnswerInviteAsync(ClientSession session, FamilyInviteAnswerType answer, long inviterId)
        {
            if (!sessionRegistry.TryGetCharacter(s => s.VisualId == inviterId, out var inviter)
                || !inviter.FamilyRequestCharacterIds.TryRemove(session.Character.CharacterId, out var invitedFamilyId))
            {
                await TooLateAsync(session, answer);
                return;
            }

            if (answer != FamilyInviteAnswerType.Accept)
            {
                await inviter.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerRefusedFamilyInvite));
                return;
            }

            var family = inviter.Family;
            if (family == null || family.FamilyId != invitedFamilyId || !family.CanInvite(inviter.CharacterId)
                || session.Character.Family != null)
            {
                await TooLateAsync(session, answer);
                return;
            }

            if (family.Members.Count >= family.MaxSize)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FamilyReachedMaxCapacity));
                return;
            }

            var addition = await familyService.AddMemberAsync(family.FamilyId, inviter.CharacterId, session.Character.CharacterId);
            if (addition == FamilyMemberAddition.FamilyFull)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FamilyReachedMaxCapacity));
            }

            if (addition == FamilyMemberAddition.StillWaiting)
            {
                await inviter.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerCanNotJoinFamilyYet));
            }

            if (addition == FamilyMemberAddition.NotAdded)
            {
                await ReloadAsync(family, inviter.CharacterId);
            }

            if (addition != FamilyMemberAddition.Added)
            {
                return;
            }

            await familyLogService.AddAsync(family.FamilyId, FamilyLogType.UserManaged, inviter.Name, session.Character.Name);
            await pubSubHub.AnnounceAsync(new FamilyChangedData
            {
                FamilyId = family.FamilyId,
                CharacterIds = { session.Character.CharacterId },
                JoinedCharacterName = session.Character.Name
            });
        }

        private static Task TooLateAsync(ClientSession session, FamilyInviteAnswerType answer)
        {
            if (answer == FamilyInviteAnswerType.Accept)
            {
                return session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.YouCanNoLongerAccept));
            }

            RequestInProgress.Settle();
            return Task.CompletedTask;
        }

        public async Task DismissAsync(ClientSession session, string? characterName)
        {
            var family = session.Character.Family;
            if (family == null || string.IsNullOrWhiteSpace(characterName))
            {
                return;
            }

            var authority = family.AuthorityOf(session.Character.CharacterId);
            if (authority != FamilyAuthority.Head && authority != FamilyAuthority.Assistant)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotAuthorizedToAcceptFamily));
                return;
            }

            var target = await familyService.FindMemberAsync(family, characterName, session.Account.Language);
            var membership = target == null ? null : family.Members.FirstOrDefault(s => s.CharacterId == target.CharacterId);
            if (target == null || membership == null)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.CanNotFind, 1, characterName));
                return;
            }

            // A lower value is a higher rank: nobody dismisses the head, their own rank or above.
            if (membership.Authority <= authority)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CanNotDismissedDeputy));
                return;
            }

            if (!await familyService.RemoveMemberAsync(family.FamilyId, session.Character.CharacterId, target.CharacterId))
            {
                await ReloadAsync(family, session.Character.CharacterId);
                return;
            }

            await familyLogService.AddAsync(family.FamilyId, FamilyLogType.FamilyManaged, target.Name);
            await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.Dismissed2));
            await ReloadAsync(family, target.CharacterId);
        }

        public async Task LeaveAsync(ClientSession session)
        {
            var family = session.Character.Family;
            if (family == null)
            {
                return;
            }

            if (family.AuthorityOf(session.Character.CharacterId) == FamilyAuthority.Head)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FamilyHeadCanNotLeave));
                return;
            }

            var askedAt = session.Character.FamilyLeaveAskedAt;
            var now = clock.GetCurrentInstant();
            if (askedAt == null || now - askedAt > LeaveAnswerTime)
            {
                session.Character.FamilyLeaveAskedAt = now;
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = new FamilyLeavePacket(),
                    Question = Game18NConstString.LeaveFamilyQuestion
                });
                return;
            }

            session.Character.FamilyLeaveAskedAt = null;
            if (await RemoveOneselfAsync(family, session.Character.CharacterId, session.Character.Name))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.LeftFamily));
            }

            await ReloadAsync(family, session.Character.CharacterId);
        }

        public async Task<bool> LeaveForDeletionAsync(ClientSession session, CharacterDto character)
        {
            if (await familyService.GetFamilyAsync(character.CharacterId) is not { } family)
            {
                return true;
            }

            if (family.AuthorityOf(character.CharacterId) == FamilyAuthority.Head)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FamilyHeadCanNotLeave));
                return false;
            }

            if (!await RemoveOneselfAsync(family, character.CharacterId, character.Name))
            {
                return false;
            }

            await ReloadAsync(family, character.CharacterId);
            return true;
        }

        private async Task<bool> RemoveOneselfAsync(Family family, long characterId, string name)
        {
            if (!await familyService.RemoveMemberAsync(family.FamilyId, characterId, characterId))
            {
                return false;
            }

            await familyLogService.AddAsync(family.FamilyId, FamilyLogType.FamilyManaged, name);
            return true;
        }

        public async Task ChangeRightAsync(ClientSession session, Packets.Enumerations.FamilyAuthority memberType, byte authorityId, byte value)
        {
            var family = session.Character.Family;
            if (family == null || family.AuthorityOf(session.Character.CharacterId) != FamilyAuthority.Head)
            {
                return;
            }

            var enabled = value == 1;
            (FamilyChange Change, FamilyRight Right)? right = (memberType, authorityId) switch
            {
                (Packets.Enumerations.FamilyAuthority.Manager, 0) => (new FamilyChange { ManagerCanInvite = enabled }, FamilyRight.Invite),
                (Packets.Enumerations.FamilyAuthority.Manager, 1) => (new FamilyChange { ManagerCanNotice = enabled }, FamilyRight.Notice),
                (Packets.Enumerations.FamilyAuthority.Manager, 2) => (new FamilyChange { ManagerCanShout = enabled }, FamilyRight.Shout),
                (Packets.Enumerations.FamilyAuthority.Manager, 3) => (new FamilyChange { ManagerCanGetHistory = enabled }, FamilyRight.History),
                (Packets.Enumerations.FamilyAuthority.Manager, 4) => (new FamilyChange { ManagerAuthorityType = (FamilyAuthorityType)value }, FamilyRight.Warehouse),
                (Packets.Enumerations.FamilyAuthority.Member, 0) => (new FamilyChange { MemberCanGetHistory = enabled }, FamilyRight.History),
                (Packets.Enumerations.FamilyAuthority.Member, 1) => (new FamilyChange { MemberAuthorityType = (FamilyAuthorityType)value }, FamilyRight.Warehouse),
                _ => null
            };
            if (right == null)
            {
                return;
            }

            var (change, loggedRight) = right.Value;

            if (!await familyService.UpdateAsync(family.FamilyId, session.Character.CharacterId, change, []))
            {
                await ReloadAsync(family, session.Character.CharacterId);
                return;
            }

            change.ApplyTo(family);
            await familyLogService.AddAsync(family.FamilyId, FamilyLogType.RightChanged, session.Character.Name,
                (byte)memberType, (byte)loggedRight, value);
            await pubSubHub.AnnounceAsync(new FamilyChangedData { FamilyId = family.FamilyId });
        }

        public async Task ShoutAsync(ClientSession session, string? message)
        {
            var family = session.Character.Family;
            if (family == null || string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            var canShout = family.AuthorityOf(session.Character.CharacterId) switch
            {
                FamilyAuthority.Head or FamilyAuthority.Assistant => true,
                FamilyAuthority.Manager => family.ManagerCanShout,
                _ => false
            };
            if (!canShout)
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NotAuthorizedToChangeFamilyShout));
                return;
            }

            if (await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                return;
            }

            await pubSubHub.SendMessageAsync(new FamilyShoutData
            {
                FamilyId = family.FamilyId,
                Message = message.Trim()
            });
        }

        // Also sent when the master refuses what a session's copy of the family allowed: the copy is behind.
        private Task ReloadAsync(Family family, long characterId) =>
            pubSubHub.AnnounceAsync(new FamilyChangedData { FamilyId = family.FamilyId, CharacterIds = { characterId } });
    }
}
