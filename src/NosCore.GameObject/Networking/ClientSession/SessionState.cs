//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Networking.ClientSession
{
    public enum SessionState
    {
        // Connected, but no account behind it yet.
        SigningIn,

        // The account asks for a second-factor code.
        AwaitingCode,

        ChoosingCharacter,

        // The character is chosen and the server reads it.
        LoadingCharacter,

        // The character is ready; the client loads and has not started the game yet.
        EnteringGame,

        // The client has started the game and its map is not on screen yet.
        Arriving,

        // The map is on screen: the player is in the game, and what others send waits for the lists sent on entering.
        ReceivingLists,

        InGame,

        // Disconnecting: its packets are no longer handled.
        Closing,

        // Saved and handed to another channel, which owns the character from then on: nothing this
        // session does afterwards is handled or written.
        HandedOver,
    }
}
