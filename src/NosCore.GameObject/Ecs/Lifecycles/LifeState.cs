//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Ecs.Lifecycles;

public enum LifeState
{
    Alive,

    // Down where they were killed, until a run, an event or an answer brings them back.
    Fallen,

    // Fallen, with a revive question open that sends them to the save point once it times out.
    AwaitingAnswer,

    // On the way back: nothing can target them and another answer changes nothing.
    Reviving,
}
