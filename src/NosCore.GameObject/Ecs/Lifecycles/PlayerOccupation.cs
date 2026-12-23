//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.ExchangeService;
using NosCore.GameObject.Services.ShopService;
using Stateless;

namespace NosCore.GameObject.Ecs.Lifecycles;

// What keeps a player busy, one thing at a time. The trade and the shop are only set and cleared here,
// together with the state. Packets without Scope.InTrade are refused while the player is not free.
public static class PlayerOccupation
{
    public static StateMachine<OccupationState, OccupationTrigger> Of(PlayerComponentBundle player)
    {
        var occupation = new StateMachine<OccupationState, OccupationTrigger>(
            () => player.Occupation, state => player.Occupation = state);

        occupation.Configure(OccupationState.Free)
            .Permit(OccupationTrigger.StartTrade, OccupationState.Trading)
            .Permit(OccupationTrigger.OpenShop, OccupationState.KeepingShop);

        occupation.Configure(OccupationState.Trading)
            .Permit(OccupationTrigger.EndTrade, OccupationState.Free);

        occupation.Configure(OccupationState.KeepingShop)
            .Permit(OccupationTrigger.CloseShop, OccupationState.Free);

        return occupation;
    }

    public static bool TryStartTrade(PlayerComponentBundle first, PlayerComponentBundle second)
    {
        var firstOccupation = Of(first);
        var secondOccupation = Of(second);
        if (!firstOccupation.CanFire(OccupationTrigger.StartTrade) || !secondOccupation.CanFire(OccupationTrigger.StartTrade))
        {
            return false;
        }

        (first.Exchange, second.Exchange) = ExchangeData.Pair(first.VisualId, second.VisualId);
        firstOccupation.Fire(OccupationTrigger.StartTrade);
        secondOccupation.Fire(OccupationTrigger.StartTrade);
        return true;
    }

    public static void EndTrade(this PlayerComponentBundle player)
    {
        Of(player).TryFire(OccupationTrigger.EndTrade);
        // Last, because a leaving player's entity can be cleared as soon as its trade is gone.
        player.Exchange = null;
    }

    public static bool TryOpenShop(this PlayerComponentBundle player, Shop shop)
    {
        if (!Of(player).TryFire(OccupationTrigger.OpenShop))
        {
            return false;
        }

        player.Shop = shop;
        return true;
    }

    public static void CloseShop(this PlayerComponentBundle player, Shop shop)
    {
        shop.IsClosed = true;
        if (ReferenceEquals(player.Shop, shop))
        {
            player.Shop = null;
            Of(player).TryFire(OccupationTrigger.CloseShop);
        }
    }
}
