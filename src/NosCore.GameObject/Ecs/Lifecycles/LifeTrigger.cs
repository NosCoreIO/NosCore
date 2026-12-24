//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Ecs.Lifecycles;

public enum LifeTrigger
{
    Fall,
    Ask,
    TimeOut,
    Revive,
    AwaitSeal,
    Seal,
    BreakSeal,
    FailToRevive,
    StandUp,
}
