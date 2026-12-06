//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Ecs;
using NosCore.Core.I18N;
using NosCore.Core.Services.IdService;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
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
    public class PjoinPacketHandler(ILogger<PjoinPacketHandler> logger, IBlacklistHub blacklistHttpCLient, IClock clock,
            IIdService<GameObject.Services.GroupService.Group> groupIdService,
            ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ISessionRegistry sessionRegistry, ICoupleBuffService coupleBuffService, IRespawnService respawnService,
            IGroupLootService groupLootService)
        : PacketHandler<PjoinPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(PjoinPacket pjoinPacket, ClientSession clientSession)
        {
            var hasTargetSession = sessionRegistry.TryGetCharacter(s =>
                s.VisualId == pjoinPacket.CharacterId, out var targetSession);

            if (!hasTargetSession && (pjoinPacket.RequestType != GroupRequestType.Sharing))
            {
                logger.LogError(logLanguage[LogLanguageKey.UNABLE_TO_REQUEST_GROUP]);
                return;
            }

            switch (pjoinPacket.RequestType)
            {
                case GroupRequestType.Requested:
                case GroupRequestType.Invited:
                    if (pjoinPacket.CharacterId == clientSession.Character.CharacterId)
                    {
                        return;
                    }

                    if (clientSession.Character.Group.Type != GroupType.Group)
                    {
                        await clientSession.SendPacketAsync(new InfoiPacket
                        {
                            Message = Game18NConstString.CantPartyAsTeamMember
                        });
                        return;
                    }

                    if (hasTargetSession && targetSession.Group.Type != GroupType.Group)
                    {
                        await clientSession.SendPacketAsync(new InfoiPacket
                        {
                            Message = Game18NConstString.PlayerIsRaidMember
                        });
                        return;
                    }

                    if (!hasTargetSession || targetSession.Group.IsGroupFull)
                    {
                        await clientSession.SendPacketAsync(new InfoiPacket
                        {
                            Message = Game18NConstString.GroupIsFull
                        });
                        return;
                    }

                    if ((targetSession.Group.Count > 1) && (clientSession.Character.Group.Count > 1))
                    {
                        await clientSession.SendPacketAsync(new InfoiPacket
                        {
                            Message = Game18NConstString.AlreadyInAnotherGroup
                        });
                        return;
                    }

                    if (await blacklistHttpCLient.IsBlacklistedEitherWayAsync(clientSession.Character.VisualId, pjoinPacket.CharacterId))
                    {
                        await clientSession.SendPacketAsync(new InfoiPacket
                        {
                            Message = Game18NConstString.AlreadyBlacklisted
                        });
                        return;
                    }

                    if (AreEnemies(clientSession.Character, targetSession))
                    {
                        await clientSession.SendPacketAsync(new InfoiPacket
                        {
                            Message = Game18NConstString.NoPartyWithOtherFaction
                        });
                        return;
                    }

                    if (targetSession.GroupRequestBlocked)
                    {
                        await clientSession.SendPacketAsync(new MsgiPacket
                        {
                            Type = MessageType.Default,
                            Message = Game18NConstString.TargetGroupBlocked
                        });
                        return;
                    }

                    if (clientSession.Character.LastGroupRequest != null)
                    {
                        var diffTimeSpan = ((Instant)clientSession.Character.LastGroupRequest).Plus(Duration.FromSeconds(5)) - clock.GetCurrentInstant();
                        if (diffTimeSpan.Seconds > 0 && diffTimeSpan.Seconds <= 5)
                        {
                            await clientSession.SendPacketAsync(new InfoiPacket
                            {
                                Message = Game18NConstString.CannotSendInvite,
                                ArgumentType = 4,
                                Game18NArguments = { diffTimeSpan.Seconds }
                            });
                            return;
                        }
                    }

                    clientSession.Character.GroupRequestCharacterIds.TryAdd(pjoinPacket.CharacterId, pjoinPacket.CharacterId);
                    clientSession.Character.LastGroupRequest = clock.GetCurrentInstant();

                    if (((clientSession.Character.Group.Count == 1) ||
                            (clientSession.Character.Group.Type == GroupType.Group))
                        && ((targetSession.Group.Count == 1) || (targetSession.Group.Type == GroupType.Group)))
                    {
                        await clientSession.SendPacketAsync(new Infoi2Packet
                        {
                            Message = Game18NConstString.YouInvitedToGroup,
                            ArgumentType = 1,
                            Game18NArguments = { targetSession.Name ?? "" }
                        });
                        await targetSession.SendPacketAsync(new Dlgi2Packet
                        {
                            Question = Game18NConstString.GroupInvite,
                            ArgumentType = 1,
                            Game18NArguments = { clientSession.Character.Name },
                            YesPacket = new PjoinPacket
                            {
                                CharacterId = clientSession.Character.CharacterId,
                                RequestType = GroupRequestType.Accepted
                            },
                            NoPacket = new PjoinPacket
                            {
                                CharacterId = clientSession.Character.CharacterId,
                                RequestType = GroupRequestType.Declined
                            }
                        });
                    }

                    break;
                case GroupRequestType.Sharing:

                    if (clientSession.Character.Group.Count == 1)
                    {
                        return;
                    }

                    if (respawnService.GetReturnPoint(clientSession.Character, clientSession.Character.MapInstance.Map.MapId) == null)
                    {
                        await clientSession.SendPacketAsync(new InfoiPacket
                        {
                            Message = Game18NConstString.CantSharePoint
                        });
                        return;
                    }

                    await clientSession.SendPacketAsync(new InfoiPacket
                    {
                        Message = Game18NConstString.RequestedSharePointOfReturn
                    });

                    var sharer = clientSession.Character;
                    await Task.WhenAll(clientSession.Character.Group.Values
                        .Where(s => s.Item2.VisualId != clientSession.Character.CharacterId)
                        .Select(s =>
                        {
                            if (!sessionRegistry.TryGetCharacter(v =>
                                v.VisualId == s.Item2.VisualId, out var session))
                            {
                                return Task.CompletedTask;
                            }

                            sharer.ReturnPointShareCharacterIds.TryAdd(s.Item2.VisualId, s.Item2.VisualId);
                            return session.SendPacketAsync(new Dlgi2Packet
                            {
                                Question = Game18NConstString.ConfirmSetPointOfReturn,
                                ArgumentType = 1,
                                Game18NArguments = { sharer.Name ?? "" },
                                YesPacket = new PjoinPacket
                                {
                                    CharacterId = clientSession.Character.CharacterId,
                                    RequestType = GroupRequestType.AcceptedShare
                                },
                                NoPacket = new PjoinPacket
                                {
                                    CharacterId = clientSession.Character.CharacterId,
                                    RequestType = GroupRequestType.DeclinedShare
                                }
                            });
                        }));

                    break;
                case GroupRequestType.Accepted:
                    var groupWasFull = false;
                    var formedGroup = false;
                    var joined = false;
                    var joiner = clientSession.Character;
                    // Accepts are taken one at a time across the server: the checks below read two
                    // groups and the joins write them, so two accepts at once could both take the
                    // last place, or both pull the same leader into a group of their own.
                    using (await GameObject.Services.GroupService.Group.MembershipLock.AcquireAsync())
                    {
                        if (!hasTargetSession || !targetSession.GroupRequestCharacterIds.Values.Contains(clientSession.Character.CharacterId))
                        {
                            return;
                        }

                        targetSession.GroupRequestCharacterIds.TryRemove(clientSession.Character.CharacterId, out _);

                        if ((clientSession.Character.Group.Count > 1) && (targetSession.Group.Count > 1)
                            || AreEnemies(clientSession.Character, targetSession))
                        {
                            return;
                        }

                        if (clientSession.Character.Group.IsGroupFull || targetSession.Group.IsGroupFull)
                        {
                            groupWasFull = true;
                        }
                        else if (clientSession.Character.Group.Count > 1)
                        {
                            targetSession.JoinGroup(clientSession.Character.Group);
                            joiner = targetSession;
                            joined = true;
                        }
                        else if (targetSession.Group.Count > 1)
                        {
                            if (targetSession.Group.Type == GroupType.Group)
                            {
                                clientSession.Character.JoinGroup(targetSession.Group);
                                joined = true;
                            }
                        }
                        else
                        {
                            // The one who invited holds the first place, and the first place leads.
                            targetSession.Group.GroupId = groupIdService.GetNextId();
                            clientSession.Character.JoinGroup(targetSession.Group);
                            clientSession.Character.GroupRequestCharacterIds.Clear();
                            formedGroup = true;
                        }
                    }

                    if (groupWasFull)
                    {
                        await clientSession.SendPacketAsync(new InfoiPacket
                        {
                            Message = Game18NConstString.GroupIsFull
                        });

                        await targetSession.SendPacketAsync(new InfoiPacket
                        {
                            Message = Game18NConstString.GroupIsFull
                        });
                        return;
                    }

                    if (clientSession.Character.Group.Type != GroupType.Group)
                    {
                        return;
                    }

                    if (joined || formedGroup)
                    {
                        await groupLootService.WelcomeAsync(joiner, formedGroup, targetSession);
                    }

                    var currentGroup = clientSession.Character.Group;

                    foreach (var member in currentGroup.Values.Where(s => s.Item2 is PlayerComponentBundle))
                    {
                        if (sessionRegistry.TryGetCharacter(s =>
                            s.VisualId == member.Item2.VisualId, out var session))
                        {
                            await session.SendPacketAsync(session.GeneratePinit());
                            await session.SendPacketsAsync(currentGroup.GeneratePst().Where(p => p.VisualId != session.VisualId));
                        }
                    }

                    groupIdService.Items[currentGroup.GroupId] = currentGroup;
                    await clientSession.Character.MapInstance.SendPacketAsync(
                        clientSession.Character.Group.GeneratePidx(clientSession.Character));
                    await coupleBuffService.RefreshAsync(currentGroup.Values.Select(s => s.Item2).OfType<PlayerComponentBundle>());

                    break;
                case GroupRequestType.Declined:
                    if (!hasTargetSession || !targetSession.GroupRequestCharacterIds.Values.Contains(clientSession.Character.CharacterId))
                    {
                        return;
                    }

                    targetSession.GroupRequestCharacterIds.TryRemove(clientSession.Character.CharacterId, out _);
                    await targetSession.SendPacketAsync(targetSession.GenerateSayi2(SayColorType.Yellow, Game18NConstString.GroupInviteRejected, 1, clientSession.Character.Name ?? ""));
                    break;
                case GroupRequestType.AcceptedShare:
                    if (!hasTargetSession || !targetSession.ReturnPointShareCharacterIds.Values.Contains(clientSession.Character.CharacterId))
                    {
                        return;
                    }

                    if (clientSession.Character.Group.Count == 1)
                    {
                        return;
                    }

                    targetSession.ReturnPointShareCharacterIds.TryRemove(clientSession.Character.CharacterId, out _);
                    if (targetSession.MapInstance?.Map is not { } sharerMap
                        || respawnService.GetReturnPoint(targetSession, sharerMap.MapId) is not { } shared)
                    {
                        await clientSession.SendPacketAsync(new InfoiPacket
                        {
                            Message = Game18NConstString.CantSharePoint
                        });
                        return;
                    }

                    respawnService.SetReturnPoint(clientSession.Character, shared.MapId, shared.X, shared.Y);
                    await clientSession.SendPacketAsync(new MsgiPacket
                    {
                        Type = MessageType.Default,
                        Message = Game18NConstString.ChangedSamePointOfReturn
                    });
                    await targetSession.SendPacketAsync(new Msgi2Packet
                    {
                        Type = MessageType.Default,
                        Message = Game18NConstString.SomeoneChangedPointOfReturn,
                        ArgumentType = 1,
                        Game18NArguments = { clientSession.Character.Name ?? "" }
                    });
                    break;
                case GroupRequestType.DeclinedShare:
                    if (!hasTargetSession || !targetSession.ReturnPointShareCharacterIds.Values.Contains(clientSession.Character.CharacterId))
                    {
                        return;
                    }

                    targetSession.ReturnPointShareCharacterIds.TryRemove(clientSession.Character.CharacterId, out _);
                    await clientSession.SendPacketAsync(new MsgiPacket
                    {
                        Type = MessageType.Default,
                        Message = Game18NConstString.RefusedSharePointOfReturn
                    });
                    await targetSession.SendPacketAsync(new Msgi2Packet
                    {
                        Type = MessageType.Default,
                        Message = Game18NConstString.SomeoneRefusedToSharePointOfReturn,
                        ArgumentType = 1,
                        Game18NArguments = { clientSession.Character.Name ?? "" }
                    });
                    break;
                default:
                    logger.LogError(logLanguage[LogLanguageKey.GROUPREQUESTTYPE_UNKNOWN]);
                    break;
            }
        }

        // In Glacernon an angel and a demon fight each other, so neither can bring the other into a party.
        private static bool AreEnemies(PlayerComponentBundle inviter, PlayerComponentBundle invited) =>
            (inviter.MapInstance is { IsAct4: true } || invited.MapInstance is { IsAct4: true })
            && inviter.Faction != FactionType.Neutral && invited.Faction != FactionType.Neutral
            && inviter.Faction != invited.Faction;
    }
}
