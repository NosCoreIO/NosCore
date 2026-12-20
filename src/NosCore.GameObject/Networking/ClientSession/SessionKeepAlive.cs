//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Networking.ClientSession
{
    public sealed class SessionKeepAlive
    {
        // Number of the last packet the client sent; each one must carry the next.
        public ushort? LastIdentity { get; set; }

        public int LastPulse { get; set; }
    }
}
