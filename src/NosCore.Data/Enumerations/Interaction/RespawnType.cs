//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Diagnostics.CodeAnalysis;

namespace NosCore.Data.Enumerations.Interaction
{
    [SuppressMessage("ReSharper", "UnusedMember.Global")]
    public enum RespawnType : long
    {
        DefaultAct1 = 0,
        ReturnAct1 = 1,
        // 2 was DefaultAct3: never stored, Act 3 maps revive with the Act 1 group. Values are stored, so none is renumbered.
        DefaultAct5 = 3,
        ReturnAct5 = 4,
        DefaultAct6 = 5,
        DefaultAct62 = 6,
        DefaultOasis = 7,
        Act4Angel = 8,
        Act4Demon = 9,
        DefaultAct8 = 10
    }
}
