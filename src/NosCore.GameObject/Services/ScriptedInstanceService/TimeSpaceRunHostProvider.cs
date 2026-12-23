//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.Algorithm.LowLevelBoostService;
using NosCore.Algorithm.TimeSpaceExperienceService;
using NosCore.Algorithm.TimeSpacePenaltyService;
using NosCore.Algorithm.TimeSpaceScoreService;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.ActProgressService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public interface ITimeSpaceRunHostProvider
    {
        TimeSpaceRunHost For(ScriptedInstance entrance);
    }

    public sealed class TimeSpaceRunHostProvider(IInventoryService inventoryService, Lazy<IMapChangeService> mapChangeService, IGameEventDispatcher gameEvents,
        ITimeSpacePenaltyService timeSpacePenaltyService, ITimeSpaceExperienceService timeSpaceExperienceService,
        ITimeSpaceScoreService timeSpaceScoreService, ILowLevelBoostService lowLevelBoostService, ILevelRequirementService levelRequirementService,
        IExperienceBonusService experienceBonusService, IExperienceProgressionService experienceProgression,
        ITimeSpaceRecordService timeSpaceRecordService, ITimeSpaceClearRewardService clearRewardService,
        IActProgressService actProgressService, Lazy<ITimeSpaceRewardService> chest, IClock clock, ILogger<TimeSpaceRunHost> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : ITimeSpaceRunHostProvider, ISingletonService
    {
        public TimeSpaceRunHost For(ScriptedInstance entrance) =>
            new(inventoryService, entrance, mapChangeService, gameEvents, timeSpacePenaltyService, timeSpaceExperienceService, timeSpaceScoreService,
                lowLevelBoostService, levelRequirementService, experienceBonusService, experienceProgression, timeSpaceRecordService, clearRewardService,
                actProgressService, chest, clock, logger, logLanguage);
    }
}
