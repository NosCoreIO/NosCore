//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;

namespace NosCore.GameObject.Services.ItemGenerationService.Item;

public static class RuneExtensions
{
    private const byte DamagedOffset = 100;

    public static byte RuneLevel(this WearableInstance gear) => (byte)(gear.Runes?.Sum(r => r.Level) ?? 0);

    // The client marks gear whose level is past a hundred as damaged.
    public static byte ShownRuneLevel(this IItemInstance item) => item is WearableInstance { Runes.Count: > 0 } gear
        ? (byte)(gear.RuneLevel() + (gear.IsRuneDamaged ? DamagedOffset : 0))
        : (byte)0;
}
