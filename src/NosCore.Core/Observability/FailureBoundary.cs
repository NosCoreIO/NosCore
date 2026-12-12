//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Core.Observability
{
    public enum FailureBoundary
    {
        Broadcast,
        Disconnect,
        EventRun,
        GameEvent,
        Hit,
        MapChange,
        MapEntity,
        MapTick,
        Packet,
        ReviveTimeout,
        Script,
        ScriptedInstance,
    }
}
