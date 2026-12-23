//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.ShellUpgradeService;
using NosCore.GameObject.Services.ShellUpgradeOptionService;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    public static class ShellMock
    {
        public static IShellUpgradeOptionService Upgrades() => new ShellUpgradeOptionService(new ShellUpgradeService());
    }
}
