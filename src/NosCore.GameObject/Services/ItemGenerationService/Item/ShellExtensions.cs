//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Data.Dto;

namespace NosCore.GameObject.Services.ItemGenerationService.Item;

public static class ShellExtensions
{
    public static byte ShellLevel(this WearableInstance gear) => (byte)(gear.ShellUpgrades?.Count ?? 0);

    public static int ShellUpgradesOf(this WearableInstance gear, EquipmentOptionDto option) =>
        gear.ShellUpgrades?.Count(t => t == option.Type) ?? 0;

    public static EquipmentOptionDto? LastRaisedOption(this WearableInstance gear) =>
        gear.ShellUpgrades is { Count: > 0 } upgrades ? gear.EquipmentOptions?.Find(o => o.Type == upgrades[^1]) : null;

    public static void LowerShell(this WearableInstance gear) => gear.ShellUpgrades = gear.ShellUpgrades?.SkipLast(1).ToList();

    public static void ResetShellUpgrades(this WearableInstance gear)
    {
        gear.ShellUpgrades = null;
        gear.IsShellDissolved = false;
    }
}
