//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public class CharacterOptionService(IPubSubHub pubSubHub, IGroupLootService groupLootService,
            ILogger<CharacterOptionService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : ICharacterOptionService
    {
        // For these boxes the client sends the state from before the click, so the new state is its opposite.
        private static readonly HashSet<GopPacketType> SentAsPreviousState =
        [
            GopPacketType.ExchangeBlocked,
            GopPacketType.FriendRequestBlocked,
            GopPacketType.FamilyRequestBlocked,
            GopPacketType.WhisperBlocked,
            GopPacketType.GroupRequestBlocked,
            GopPacketType.HatInVisible,
            GopPacketType.LockInterface,
            GopPacketType.ToggleCooldown,
            GopPacketType.ToggleHp
        ];

        private static readonly Dictionary<GopPacketType, (Game18NConstString WhenSet, Game18NConstString WhenCleared)> Messages = new()
        {
            [GopPacketType.ExchangeBlocked] = (Game18NConstString.TradeBlocked, Game18NConstString.TradeAllowed),
            [GopPacketType.FriendRequestBlocked] = (Game18NConstString.FriendBlocked, Game18NConstString.FriendAllowed),
            [GopPacketType.FamilyRequestBlocked] = (Game18NConstString.FamilyBlocked, Game18NConstString.FamilyAllowed),
            [GopPacketType.WhisperBlocked] = (Game18NConstString.WhisperBlocked, Game18NConstString.WhisperAllowed),
            [GopPacketType.GroupRequestBlocked] = (Game18NConstString.GroupRequestBlocked, Game18NConstString.GroupRequestAllowed),
            [GopPacketType.PetAutoRelive] = (Game18NConstString.PetWillReviveAfterDeath, Game18NConstString.PetWillReturnMinilandAfterDeath),
            [GopPacketType.PartnerAutoRelive] = (Game18NConstString.PartnerWillReviveAfterDeath, Game18NConstString.PartnerWillReturnMinilandAfterDeath),
            [GopPacketType.HeroChatBlocked] = (Game18NConstString.SpeakerDisabled, Game18NConstString.SpeakerEnabled),
            [GopPacketType.QuickGetUp] = (Game18NConstString.ClickToGetUp, Game18NConstString.FastGetUpDisabled),
            [GopPacketType.EmoticonsBlocked] = (Game18NConstString.SmileysDisabled, Game18NConstString.SmileysEnabled),
            [GopPacketType.HpBlocked] = (Game18NConstString.HpStatusDisabled, Game18NConstString.HpStatusEnabled),
            [GopPacketType.BuffBlocked] = (Game18NConstString.BuffSequenceHidden, Game18NConstString.BuffSequenceShown),
            [GopPacketType.LockInterface] = (Game18NConstString.UIElementsAreNowLocked, Game18NConstString.UIElementsAreNowUnlocked),
            [GopPacketType.MinilandInviteBlocked] = (Game18NConstString.MinilandInviteBlocked, Game18NConstString.MinilandInvitePermitted),
        };

        public async Task SetAsync(ClientSession session, GopPacketType option, bool isActive)
        {
            if (!Enum.IsDefined(option))
            {
                return;
            }

            var character = session.Character;
            if (option == GopPacketType.GroupSharing)
            {
                // The party menu's "Loot sharing" button sends 0 and "Loot by order" sends 1.
                await groupLootService.ChangeSharingAsync(character, !isActive);
                await session.SendPacketAsync(character.GenerateStat());
                return;
            }

            var value = SentAsPreviousState.Contains(option) ? !isActive : isActive;
            var before = character.GetOption(option);
            character.SetOption(option, value);

            // Friend requests and whispers are checked on the master server, so it needs the new state.
            if (option is GopPacketType.FriendRequestBlocked or GopPacketType.WhisperBlocked)
            {
                await TellMasterAsync(session, option, () => session.Character.SetOption(option, before));
            }

            if (option == GopPacketType.HatInVisible)
            {
                await session.SendPacketAsync(character.GenerateEq());
            }

            if (Messages.TryGetValue(option, out var message))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, value ? message.WhenSet : message.WhenCleared));
            }

            await session.SendPacketAsync(character.GenerateStat());
        }

        public Task RejectFriendRequestsAsync(ClientSession session, bool rejects)
        {
            var before = session.Character.RejectsFriendRequests;
            session.Character.RejectsFriendRequests = rejects;
            return TellMasterAsync(session, GopPacketType.FriendRequestBlocked, () => session.Character.RejectsFriendRequests = before);
        }

        private async Task TellMasterAsync(ClientSession session, GopPacketType option, Action undo)
        {
            bool published;
            try
            {
                published = await PublishAsync(session);
            }
            catch (MasterUnavailableException)
            {
                undo();
                throw;
            }

            if (!published)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.GAME_OPTION_REJECTED], option, session.Character.CharacterId);
            }
        }

        private Task<bool> PublishAsync(ClientSession session) =>
            pubSubHub.SubscribeAsync(new Subscriber
            {
                Id = session.SessionId,
                Registration = session.Auth.Registration,
                Name = session.Account.Name,
                Language = session.Account.Language,
                ConnectedCharacter = session.PlayedCharacter
            });
    }
}
