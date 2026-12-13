//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using NodaTime;
using NosCore.Data.Enumerations.Family;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService
{
    public class FamilyMembershipService(ISessionRegistry sessionRegistry, IBlacklistHub blacklistHub, IClock clock,
            IFamilyService familyService, IPubSubHub pubSubHub, IFamilyLogService familyLogService, IPenaltyService penaltyService)
        : IFamilyMembershipService
    {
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

            if (!sessionRegistry.TryGetCharacter(s => s.Name == characterName, out var target)
                || target.CharacterId == session.Character.CharacterId)
            {
                await session.SendPacketAsync(I18NPackets.Infoi2(Game18NConstString.CanNotFind, 1, characterName));
                return;
            }

            if (await blacklistHub.IsBlacklistedEitherWayAsync(session.Character.VisualId, target.CharacterId))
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

            if (addition == FamilyMemberAddition.NotAdded)
            {
                // The master refused what the inviter's copy of the family allowed: the copy is behind.
                await pubSubHub.SendMessageAsync(new FamilyChangedData
                {
                    FamilyId = family.FamilyId,
                    CharacterIds = { inviter.CharacterId }
                });
            }

            if (addition != FamilyMemberAddition.Added)
            {
                return;
            }

            await familyLogService.AddAsync(family.FamilyId, FamilyLogType.UserManaged, inviter.Name, session.Character.Name);
            await pubSubHub.SendMessageAsync(new FamilyChangedData
            {
                FamilyId = family.FamilyId,
                CharacterIds = { session.Character.CharacterId },
                JoinedCharacterName = session.Character.Name
            });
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

            var target = await familyService.FindCharacterAsync(characterName);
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
                // The master refused what this session's copy of the family allowed: the copy is behind.
                await pubSubHub.SendMessageAsync(new FamilyChangedData
                {
                    FamilyId = family.FamilyId,
                    CharacterIds = { session.Character.CharacterId }
                });
                return;
            }

            await familyLogService.AddAsync(family.FamilyId, FamilyLogType.FamilyManaged, target.Name);
            await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.Dismissed2));
            await pubSubHub.SendMessageAsync(new FamilyChangedData
            {
                FamilyId = family.FamilyId,
                CharacterIds = { target.CharacterId }
            });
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

            if (!await familyService.RemoveMemberAsync(family.FamilyId, session.Character.CharacterId, session.Character.CharacterId))
            {
                // The master refused what this session's copy of the family allowed: the copy is behind.
                await pubSubHub.SendMessageAsync(new FamilyChangedData
                {
                    FamilyId = family.FamilyId,
                    CharacterIds = { session.Character.CharacterId }
                });
                return;
            }

            await familyLogService.AddAsync(family.FamilyId, FamilyLogType.FamilyManaged, session.Character.Name);
            await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.LeftFamily));
            await pubSubHub.SendMessageAsync(new FamilyChangedData
            {
                FamilyId = family.FamilyId,
                CharacterIds = { session.Character.CharacterId }
            });
        }

        public async Task ChangeRightAsync(ClientSession session, Packets.Enumerations.FamilyAuthority memberType, byte authorityId, byte value)
        {
            var family = session.Character.Family;
            if (family == null || family.AuthorityOf(session.Character.CharacterId) != FamilyAuthority.Head)
            {
                return;
            }

            var enabled = value == 1;
            var change = (memberType, authorityId) switch
            {
                (Packets.Enumerations.FamilyAuthority.Manager, 0) => new FamilyChange { ManagerCanInvite = enabled },
                (Packets.Enumerations.FamilyAuthority.Manager, 1) => new FamilyChange { ManagerCanNotice = enabled },
                (Packets.Enumerations.FamilyAuthority.Manager, 2) => new FamilyChange { ManagerCanShout = enabled },
                (Packets.Enumerations.FamilyAuthority.Manager, 3) => new FamilyChange { ManagerCanGetHistory = enabled },
                (Packets.Enumerations.FamilyAuthority.Manager, 4) => new FamilyChange { ManagerAuthorityType = (FamilyAuthorityType)value },
                (Packets.Enumerations.FamilyAuthority.Member, 0) => new FamilyChange { MemberCanGetHistory = enabled },
                (Packets.Enumerations.FamilyAuthority.Member, 1) => new FamilyChange { MemberAuthorityType = (FamilyAuthorityType)value },
                _ => null
            };
            if (change == null)
            {
                return;
            }

            if (!await familyService.UpdateAsync(family.FamilyId, session.Character.CharacterId, change, []))
            {
                // The master refused what this session's copy of the family allowed: the copy is behind.
                await pubSubHub.SendMessageAsync(new FamilyChangedData
                {
                    FamilyId = family.FamilyId,
                    CharacterIds = { session.Character.CharacterId }
                });
                return;
            }

            change.ApplyTo(family);
            // The history numbers rights from one where f_auth numbers them from zero; unverified in a client.
            await familyLogService.AddAsync(family.FamilyId, FamilyLogType.RightChanged, session.Character.Name,
                (byte)memberType, authorityId + 1, value);
            await pubSubHub.SendMessageAsync(new FamilyChangedData { FamilyId = family.FamilyId });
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
            if (!canShout || await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                return;
            }

            await pubSubHub.SendMessageAsync(new FamilyShoutData
            {
                FamilyId = family.FamilyId,
                Message = message.Trim()
            });
        }
    }
}
