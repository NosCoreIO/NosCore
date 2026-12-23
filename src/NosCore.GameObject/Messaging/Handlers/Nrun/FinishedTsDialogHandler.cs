//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Quest;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // The client closes a time-space talk with any of these runners, depending on the talk.
    internal static class TsDialogClose
    {
        public static async Task CloseAsync(IStoryScriptService storyScriptService, IScriptedInstanceService scriptedInstanceService,
            ClientSession session)
        {
            if (session.Character.Script is { } script)
            {
                await storyScriptService.RunScriptAsync(session.Character, new ScriptClientPacket
                {
                    Type = QuestActionType.Dialog,
                    FirstArgument = script.ScriptId,
                    SecondArgument = script.ScriptStepId,
                });
            }

            if (scriptedInstanceService.GetRun(session.Character.MapInstance.MapInstanceId) is { } run)
            {
                await run.DialogClosedAsync(session.Character.CharacterId);
            }
        }
    }

    [UsedImplicitly]
    public sealed class FinishedTsDialogHandler(IStoryScriptService storyScriptService, IScriptedInstanceService scriptedInstanceService)
        : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.FinishedTSDialog;

        public NrunOrigin Origin => NrunOrigin.Anywhere;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet) =>
            TsDialogClose.CloseAsync(storyScriptService, scriptedInstanceService, session);
    }

    [UsedImplicitly]
    public sealed class FinishedTsDialog2Handler(IStoryScriptService storyScriptService, IScriptedInstanceService scriptedInstanceService)
        : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.FinishedTSDialog2;

        public NrunOrigin Origin => NrunOrigin.Anywhere;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet) =>
            TsDialogClose.CloseAsync(storyScriptService, scriptedInstanceService, session);
    }

    [UsedImplicitly]
    public sealed class FinishedTsHandler(IStoryScriptService storyScriptService, IScriptedInstanceService scriptedInstanceService)
        : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.FinishedTs;

        public NrunOrigin Origin => NrunOrigin.Anywhere;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet) =>
            TsDialogClose.CloseAsync(storyScriptService, scriptedInstanceService, session);
    }

    [UsedImplicitly]
    public sealed class FinishedTs2Handler(IStoryScriptService storyScriptService, IScriptedInstanceService scriptedInstanceService)
        : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.FinishedTS2;

        public NrunOrigin Origin => NrunOrigin.Anywhere;

        public Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet) =>
            TsDialogClose.CloseAsync(storyScriptService, scriptedInstanceService, session);
    }
}
