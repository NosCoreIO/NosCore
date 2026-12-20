//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Audit
{
    public enum PlayerActionType : byte
    {
        TradeItemGiven,
        TradeGoldGiven,
        TradeBankGoldGiven,
        ItemDropped,
        ItemPickedUp,
        ItemDestroyed,
        NpcShopBought,
        NpcShopSold,
        PlayerShopBought,
        BazaarListed,
        BazaarBought,
        BazaarClaimed,
        ParcelClaimed,
        CommandUsed
    }
}
