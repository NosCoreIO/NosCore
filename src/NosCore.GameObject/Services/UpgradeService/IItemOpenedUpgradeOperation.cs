//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.UpgradeService;

// An upgrade whose window is opened by using an item rather than at an NPC.
public interface IItemOpenedUpgradeOperation : IUpgradeOperation
{
    bool IsOpenedBy(ItemDto item);

    // Tells the window which kind of item opened it.
    short? WindowArgument => null;

    short SecondWindowArgument => 0;
}
