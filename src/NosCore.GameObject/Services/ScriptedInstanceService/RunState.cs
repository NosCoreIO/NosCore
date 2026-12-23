//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public enum RunState
    {
        // Built, with its script not called yet.
        Waiting,

        // The script has set the run up; the player who opened it has not said yes to starting.
        AwaitingConfirmation,

        UnderWay,

        // Won, lost or out of time, and the players have not been told yet.
        Ending,

        Ended,

        // Its script threw or never returned, so nothing it asked for is carried out any more.
        Abandoned,
    }
}
