//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Networking;
using NodaTime;
using System.Threading.Tasks;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerRestExtensions
{
    // Attacking keeps a player on their feet for a while; being hit does not.
    private static readonly Duration SitLockAfterAttack = Duration.FromSeconds(3);

    public static bool CanSitDown(this PlayerComponentBundle player, Instant now) =>
        now - player.LastAttack >= SitLockAfterAttack;

    private static readonly Duration CombatWindow = Duration.FromSeconds(20);

    public static bool IsInCombat(this PlayerComponentBundle player, Instant now) =>
        now - player.LastAttack < CombatWindow || now - player.LastDamaged < CombatWindow;

    public static Task RestAsync(this PlayerComponentBundle player)
    {
        if (player.IsSitting)
        {
            return player.StandUpAsync();
        }

        player.IsSitting = true;
        return player.MapInstance.SendPacketAsync(player.GenerateRest());
    }

    public static async Task StandUpAsync(this PlayerComponentBundle player)
    {
        player.IsSitting = false;
        await player.ClearMealAsync();
        await player.MapInstance.SendPacketAsync(player.GenerateRest());
    }

    // Cleared on every stand-up as well as on the tick, or standing and sitting back down within
    // one tick would keep the meal.
    public static async Task ClearMealAsync(this PlayerComponentBundle player)
    {
        var digestion = player.Digestion;
        await digestion.Lock.WaitAsync();
        try
        {
            digestion.Food.Clear();
        }
        finally
        {
            digestion.Lock.Release();
        }
    }
}
