//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs;

// Each IInstanceRun method has one handler: the run turns the script's call into a verb record and hands
// it over, the way a packet reaches its packet handler. Handlers are shared by every run, so whatever a
// run has to remember stays on the run.
public interface IScriptVerbHandler;

public interface IScriptVerbHandler<in TVerb> : IScriptVerbHandler
{
    void Handle(ScriptedInstanceRun run, TVerb verb);
}

// A verb that answers the script instead of changing the run.
public interface IScriptQueryHandler<in TQuery, out TResult> : IScriptVerbHandler
{
    TResult Handle(ScriptedInstanceRun run, TQuery query);
}
