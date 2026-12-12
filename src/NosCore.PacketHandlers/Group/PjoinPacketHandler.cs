//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Group
{
    public class PjoinPacketHandler(ILogger<PjoinPacketHandler> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry, IGroupInviteService groupInviteService,
            IReturnPointShareService returnPointShareService, ICoupleBuffService coupleBuffService,
            IGroupLootService groupLootService)
        : PacketHandler<PjoinPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(PjoinPacket pjoinPacket, ClientSession clientSession)
        {
            var character = clientSession.Character;
            if (pjoinPacket.RequestType == GroupRequestType.Sharing)
            {
                await ShareAsync(character);
                return;
            }

            if (!sessionRegistry.TryGetCharacter(s => s.VisualId == pjoinPacket.CharacterId, out var target))
            {
                logger.LogError(logLanguage[LogLanguageKey.UNABLE_TO_REQUEST_GROUP]);
                return;
            }

            switch (pjoinPacket.RequestType)
            {
                case GroupRequestType.Requested:
                case GroupRequestType.Invited:
                    if (target.CharacterId != character.CharacterId)
                    {
                        await InviteAsync(character, target);
                    }

                    break;
                case GroupRequestType.Accepted:
                    await AcceptAsync(character, target);
                    break;
                case GroupRequestType.Declined:
                    if (groupInviteService.TakeInvite(target, character.CharacterId))
                    {
                        await target.SendPacketAsync(target.GenerateSayi2(SayColorType.Yellow, Game18NConstString.GroupInviteRejected, 1, character.Name ?? ""));
                    }

                    break;
                case GroupRequestType.AcceptedShare:
                    await AcceptShareAsync(character, target);
                    break;
                case GroupRequestType.DeclinedShare:
                    if (!returnPointShareService.TakeOffer(target, character.CharacterId))
                    {
                        return;
                    }

                    await character.SendPacketAsync(new MsgiPacket
                    {
                        Type = MessageType.Default,
                        Message = Game18NConstString.RefusedSharePointOfReturn
                    });
                    await target.SendPacketAsync(new Msgi2Packet
                    {
                        Type = MessageType.Default,
                        Message = Game18NConstString.SomeoneRefusedToSharePointOfReturn,
                        ArgumentType = 1,
                        Game18NArguments = { character.Name ?? "" }
                    });
                    break;
                default:
                    logger.LogError(logLanguage[LogLanguageKey.GROUPREQUESTTYPE_UNKNOWN]);
                    break;
            }
        }

        private async Task InviteAsync(PlayerComponentBundle inviter, PlayerComponentBundle invited)
        {
            if (await groupInviteService.CanInviteAsync(inviter, invited) is { } refusal)
            {
                if (refusal.Message == Game18NConstString.TargetGroupBlocked)
                {
                    await inviter.SendPacketAsync(new MsgiPacket { Type = MessageType.Default, Message = refusal.Message });
                }
                else if (refusal.WaitSeconds > 0)
                {
                    await inviter.SendPacketAsync(new InfoiPacket
                    {
                        Message = refusal.Message,
                        ArgumentType = 4,
                        Game18NArguments = { refusal.WaitSeconds }
                    });
                }
                else
                {
                    await inviter.SendPacketAsync(new InfoiPacket { Message = refusal.Message });
                }

                return;
            }

            groupInviteService.RegisterInvite(inviter, invited.CharacterId);
            await inviter.SendPacketAsync(new Infoi2Packet
            {
                Message = Game18NConstString.YouInvitedToGroup,
                ArgumentType = 1,
                Game18NArguments = { invited.Name ?? "" }
            });
            await invited.SendPacketAsync(new Dlgi2Packet
            {
                Question = Game18NConstString.GroupInvite,
                ArgumentType = 1,
                Game18NArguments = { inviter.Name },
                YesPacket = new PjoinPacket
                {
                    CharacterId = inviter.CharacterId,
                    RequestType = GroupRequestType.Accepted
                },
                NoPacket = new PjoinPacket
                {
                    CharacterId = inviter.CharacterId,
                    RequestType = GroupRequestType.Declined
                }
            });
        }

        private async Task AcceptAsync(PlayerComponentBundle invited, PlayerComponentBundle inviter)
        {
            var result = await groupInviteService.AcceptAsync(invited, inviter);
            switch (result.Outcome)
            {
                case GroupAcceptOutcome.GroupFull:
                    await invited.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.GroupIsFull });
                    await inviter.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.GroupIsFull });
                    return;
                case GroupAcceptOutcome.Ignored:
                    return;
            }

            if (result.Joiner is { } joiner)
            {
                await groupLootService.WelcomeAsync(joiner, result.Outcome == GroupAcceptOutcome.Formed, inviter);
            }

            var group = invited.Group;
            foreach (var member in group.Values.Select(s => s.Item2))
            {
                if (sessionRegistry.TryGetCharacter(s => s.VisualId == member.VisualId, out var session))
                {
                    await session.SendPacketAsync(session.GeneratePinit());
                    await session.SendPacketsAsync(group.GeneratePst().Where(p => p.VisualId != session.VisualId));
                }
            }

            await invited.MapInstance.SendPacketAsync(group.GeneratePidx(invited));
            await coupleBuffService.RefreshAsync(group.Values.Select(s => s.Item2));
        }

        private async Task ShareAsync(PlayerComponentBundle sharer)
        {
            if (sharer.Group.Count == 1)
            {
                return;
            }

            if (!returnPointShareService.HasReturnPoint(sharer))
            {
                await sharer.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.CantSharePoint });
                return;
            }

            await sharer.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.RequestedSharePointOfReturn });
            await Task.WhenAll(returnPointShareService.Offer(sharer).Select(member => member.SendPacketAsync(new Dlgi2Packet
            {
                Question = Game18NConstString.ConfirmSetPointOfReturn,
                ArgumentType = 1,
                Game18NArguments = { sharer.Name ?? "" },
                YesPacket = new PjoinPacket
                {
                    CharacterId = sharer.CharacterId,
                    RequestType = GroupRequestType.AcceptedShare
                },
                NoPacket = new PjoinPacket
                {
                    CharacterId = sharer.CharacterId,
                    RequestType = GroupRequestType.DeclinedShare
                }
            })));
        }

        private async Task AcceptShareAsync(PlayerComponentBundle member, PlayerComponentBundle sharer)
        {
            if (member.Group.Count == 1 || !returnPointShareService.TakeOffer(sharer, member.CharacterId))
            {
                return;
            }

            if (!returnPointShareService.Accept(member, sharer))
            {
                await member.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.CantSharePoint });
                return;
            }

            await member.SendPacketAsync(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.ChangedSamePointOfReturn
            });
            await sharer.SendPacketAsync(new Msgi2Packet
            {
                Type = MessageType.Default,
                Message = Game18NConstString.SomeoneChangedPointOfReturn,
                ArgumentType = 1,
                Game18NArguments = { member.Name ?? "" }
            });
        }
    }
}
