//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Networking.ClientSession
{
    public enum SessionState
    {
        // Logging in or on the character screen.
        Entering,

        InGame,

        // Disconnecting: its packets are no longer handled.
        Closing,

        // Saved and handed to another channel, which owns the character from then on: nothing this
        // session does afterwards is handled or written.
        HandedOver,
    }
}
