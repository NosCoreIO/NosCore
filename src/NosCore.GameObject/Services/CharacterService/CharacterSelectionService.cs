//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Core.Observability;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PresenceHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Shared.I18N;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public interface ICharacterSelectionService
    {
        Task SelectAsync(ClientSession session, byte slot);
    }

    public class CharacterSelectionService(IDao<CharacterDto, long> characterDao, ILogger<CharacterSelectionService> logger,
            IOptions<WorldConfiguration> configuration, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            ICharacterLoadService characterLoadService,
            ICharacterInitializationService characterInitializationService, IChannelHub channelHub,
            IPresenceHub presenceHub, IClock clock, TimeProvider time)
        : ICharacterSelectionService
    {
        // A client asks for the game within a second of its choice, and what is sent to it until then is held in memory.
        public static readonly TimeSpan StartWait = TimeSpan.FromMinutes(1);

        public async Task SelectAsync(ClientSession session, byte slot)
        {
            var characterDto = await
                characterDao.FirstOrDefaultAsync(s =>
                    (s.AccountId == session.Account.AccountId) && (s.Slot == slot)
                    && (s.State == CharacterState.Active) && s.ServerId == configuration.Value.ServerId);
            if (characterDto == null)
            {
                logger.LogError(logLanguage[LogLanguageKey.CHARACTER_SLOT_EMPTY], slot, session.Account.AccountId);
                return;
            }

            if (!session.Life.TryFire(SessionTrigger.SelectCharacter))
            {
                return;
            }

            var chosen = new Data.WebApi.Character
            {
                Name = characterDto.Name ?? string.Empty,
                Id = characterDto.CharacterId,
                FriendRequestBlocked = characterDto.FriendRequestBlocked,
                WhisperBlocked = characterDto.WhisperBlocked
            };
            session.ChosenCharacter = chosen;
            var subscriber = new Subscriber
            {
                Id = session.SessionId,
                Name = session.Account.Name,
                Language = session.Account.Language,
                ConnectedCharacter = chosen
            };

            async Task ReportDepartureAsync()
            {
                try
                {
                    await presenceHub.CharacterLeftAsync(chosen, session.SessionId, session.Auth.Registration, Occurrence.Now(clock));
                }
                catch (Exception ex)
                {
                    NosCoreMetrics.RecordFailure(FailureBoundary.Disconnect);
                    logger.LogWarning(ex, logLanguage[LogLanguageKey.DISCONNECT_STEP_FAILED], nameof(IPresenceHub), session.SessionId);
                }
            }

            Ecs.PlayerComponentBundle character;
            var loaded = false;
            try
            {
                if (!await session.Auth.PublishCharacterAsync(subscriber, channelHub, time))
                {
                    if (!session.IsClosing)
                    {
                        await session.DisconnectAsync();
                    }

                    return;
                }

                // The socket can close while the disconnect handler is still waiting for this packet's lock.
                if (session.IsClosing || session.Channel?.IsClosed == true || !session.Auth.HasClaim)
                {
                    return;
                }

                character = await characterLoadService.LoadAsync(session, characterDto);
                loaded = true;
            }
            finally
            {
                if (!loaded)
                {
                    await session.Auth.AbandonSelectionAsync(ReportDepartureAsync);
                }
            }

            await characterInitializationService.InitializeAsync(character);

            await session.SendPacketAsync(new OkPacket());
            if (session.Life.TryFire(SessionTrigger.FinishLoading))
            {
                _ = CloseUnlessStartedAsync(session);
            }
        }

        private async Task CloseUnlessStartedAsync(ClientSession session)
        {
            try
            {
                await session.Disconnected.WaitAsync(StartWait, time);
            }
            catch (TimeoutException) when (session.Life.State == SessionState.EnteringGame)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.GAME_NEVER_STARTED], session.SessionId, session.Account.Name);
                await session.DisconnectAsync();
            }
            catch (TimeoutException)
            {
            }
        }
    }
}
