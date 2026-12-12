//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Shared.I18N;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public interface ICharacterSelectionService
    {
        Task SelectAsync(ClientSession session, byte slot);
    }

    public class CharacterSelectionService(IDao<CharacterDto, long> characterDao, ILogger<CharacterSelectionService> logger,
            IOptions<WorldConfiguration> configuration, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            IPubSubHub pubSubHub, ICharacterLoadService characterLoadService,
            ICharacterInitializationService characterInitializationService)
        : ICharacterSelectionService
    {
        public async Task SelectAsync(ClientSession session, byte slot)
        {
            var characterDto = await
                characterDao.FirstOrDefaultAsync(s =>
                    (s.AccountId == session.Account.AccountId) && (s.Slot == slot)
                    && (s.State == CharacterState.Active) && s.ServerId == configuration.Value.ServerId);
            if (characterDto == null)
            {
                logger.LogError(logLanguage[LogLanguageKey.CHARACTER_SLOT_EMPTY], new
                {
                    session.Account.AccountId,
                    Slot = slot
                });
                return;
            }

            await pubSubHub.SubscribeAsync(new Subscriber
            {
                Id = session.SessionId,
                Name = session.Account.Name,
                Language = session.Account.Language,
                ConnectedCharacter = new Data.WebApi.Character
                {
                    Name = characterDto.Name ?? string.Empty,
                    Id = characterDto.CharacterId,
                    FriendRequestBlocked = characterDto.FriendRequestBlocked,
                    WhisperBlocked = characterDto.WhisperBlocked
                }
            });

            var character = await characterLoadService.LoadAsync(session, characterDto);

#pragma warning disable CS0618
            await session.SendPacketsAsync(character.GenerateInv(logger, logLanguage));
#pragma warning restore CS0618
            await session.SendPacketAsync(character.GenerateMlobjlst());

            await characterInitializationService.InitializeAsync(character);

            await session.SendPacketAsync(new OkPacket());
        }
    }
}
