//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Instances.Abstractions;

namespace NosCore.GameObject.Services.ScriptedInstanceService;

// What a script sees during one trigger. Once that trigger is abandoned, a script still
// running in the background can no longer reach the run.
[ClosableScope(typeof(IInstanceRun))]
internal sealed partial class InstanceRunScope;
