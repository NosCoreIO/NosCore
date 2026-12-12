//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.ItemGenerationService;
using System.Threading.Tasks;
using StatData = NosCore.GameObject.InterChannelCommunication.Messages.StatData;

namespace NosCore.GameObject.Services.ChannelCommunicationService.Handlers
{
    public class StatDataMessageChannelCommunicationMessageHandler(ILogger<StatDataMessageChannelCommunicationMessageHandler> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage, IOptions<WorldConfiguration> worldConfiguration, ISessionRegistry sessionRegistry,
        ILevelService levelService, IClassChangeService classChangeService, IItemCatalog itemCatalog)
        : ChannelCommunicationMessageHandler<StatData>
    {
        public override async Task Handle(StatData data)
        {
            var session = sessionRegistry.GetSession(s => s.Character.Name == data.Character?.Name);

            if (session == null)
            {
                return;
            }

            var character = session.Character;
            switch (data.ActionType)
            {
                case UpdateStatActionType.UpdateLevel:
                    await levelService.SetLevelAsync(character, (byte)data.Data);
                    break;
                case UpdateStatActionType.UpdateJobLevel:
                    await levelService.SetJobLevelAsync(character, (byte)data.Data);
                    break;
                case UpdateStatActionType.UpdateHeroLevel:
                    await levelService.SetHeroLevelAsync(character, (byte)data.Data);
                    break;
                case UpdateStatActionType.UpdateReputation:
                    await character.SetReputationAsync(data.Data);
                    break;
                case UpdateStatActionType.UpdateGold:
                    if (character.Gold + data.Data > worldConfiguration.Value.MaxGoldAmount)
                    {
                        return;
                    }

                    await character.SetGoldAsync(data.Data, itemCatalog);
                    break;
                case UpdateStatActionType.UpdateClass:
                    await classChangeService.ChangeClassAsync(session, (CharacterClassType)data.Data);
                    break;
                default:
                    logger.LogError(logLanguage[LogLanguageKey.UNKWNOWN_RECEIVERTYPE]);
                    break;
            }
        }
    }
}
