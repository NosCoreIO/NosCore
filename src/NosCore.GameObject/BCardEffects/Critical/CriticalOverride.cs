//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.BCardEffects.Critical;

public static class CriticalOverride
{
    // A "never" on the same entity outlasts any "always" or chance it also carries.
    public static int Raise(int? current, int chance) => current == 0 ? 0 : System.Math.Max(current ?? 0, chance);
}
