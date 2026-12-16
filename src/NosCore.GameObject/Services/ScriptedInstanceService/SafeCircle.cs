//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.Map;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // The safe circle a boss's breath spares, as the official servers show it on the floor: once a dowsing rod finds
    // it, to the whole map (eff_g 821 9996 x y 0), and as the breath strikes (eff_g 821 9997 x y 0, then 9997 0 0 1).
    public static class SafeCircle
    {
        public const ushort Effect = 821;
        public const int Found = 9996;
        public const int Open = 9997;

        public static GroundEffectPacket Shown(int kind, short x, short y) => new()
        {
            Effect = Effect,
            XYCoordinates = kind.ToString(System.Globalization.CultureInfo.InvariantCulture),
            MapX = (ushort)x,
            MapY = (ushort)y,
            IsRemoval = false
        };

        public static GroundEffectPacket Gone(int kind) => new()
        {
            Effect = Effect,
            XYCoordinates = kind.ToString(System.Globalization.CultureInfo.InvariantCulture),
            MapX = 0,
            MapY = 0,
            IsRemoval = true
        };
    }
}
