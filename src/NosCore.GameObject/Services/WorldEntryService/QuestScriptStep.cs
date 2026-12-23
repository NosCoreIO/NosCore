//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Core.Observability;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Shared.I18N;
using System.Threading.Tasks;
using System;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class QuestScriptStep(IStoryScriptService storyScriptService, IQuestService questService, ILogger<QuestScriptStep> logger,
    ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IWorldEntryStep
{
    public int Order => 100;

    public async Task SendAsync(ClientSession session)
    {
        var character = session.Character;
        if (character.CurrentScriptId == null)
        {
            try
            {
                await storyScriptService.RunScriptAsync(character);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, logLanguage[LogLanguageKey.FIRST_QUEST_SCRIPT_FAILED], character.CharacterId);
                NosCoreMetrics.RecordFailure(FailureBoundary.Script);
            }
        }
        else if (character.Script is { } currentStep)
        {
            await questService.PayPassedStoryQuestsAsync(character);
            await session.SendPacketAsync(new ScriptPacket
            {
                ScriptId = currentStep.ScriptId,
                ScriptStepId = currentStep.ScriptStepId,
            });
        }
    }
}
