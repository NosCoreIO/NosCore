//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.GambleService;
using NosCore.Algorithm.RarityPointService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Data.Enumerations.Items;
using JetBrains.Annotations;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.UpgradeService;

[UsedImplicitly]
public sealed class RarifyOperation(IRandomProvider random,
        IItemCatalog itemCatalog, IRarityPointService rarityPoints, IGambleService gamble)
    : RarifyOperationBase(random, itemCatalog, rarityPoints, gamble)
{
    public override UpgradePacketType Kind => UpgradePacketType.RarifyItem;

    protected override bool IsProtected => false;
}

[UsedImplicitly]
public sealed class RarifyProtectedOperation(IRandomProvider random,
        IItemCatalog itemCatalog, IRarityPointService rarityPoints, IGambleService gamble)
    : RarifyOperationBase(random, itemCatalog, rarityPoints, gamble)
{
    public override UpgradePacketType Kind => UpgradePacketType.RarifyItemProtected;

    protected override bool IsProtected => true;
}
