//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerFullnessExtensions
{
    private const int LossPerTick = 14;
    private const int TicksPerUpdate = 3;
    private const int CombatUpdate = 21;

    public static Task ShowFullnessAsync(this PlayerComponentBundle player)
    {
        player.Digestion.UnsentFullnessLoss = 0;
        player.Digestion.HasCombatLoss = false;
        return player.SendPacketAsync(new FoodPacket { FoodValue = player.Fullness });
    }

    public static bool TickFullness(this PlayerComponentBundle player)
    {
        var state = player.Digestion;
        state.FullnessTicks = (state.FullnessTicks + 1) % TicksPerUpdate;
        return player.Fullness > 0 && Spend(player, LossPerTick);
    }

    public static Task SpendFullnessOnHitAsync(this PlayerComponentBundle player, int amount)
    {
        if (player.IsChangingMapInstance || player.Fullness <= 0)
        {
            return Task.CompletedTask;
        }

        player.Digestion.HasCombatLoss = true;
        return Spend(player, amount) ? player.ShowFullnessAsync() : Task.CompletedTask;
    }

    private static bool Spend(PlayerComponentBundle player, int amount)
    {
        var state = player.Digestion;
        player.Fullness = Math.Max(0, player.Fullness - amount);
        state.UnsentFullnessLoss += amount;
        return player.Fullness == 0 || (state.HasCombatLoss
            ? state.UnsentFullnessLoss >= CombatUpdate
            : state.FullnessTicks == 0);
    }
}
