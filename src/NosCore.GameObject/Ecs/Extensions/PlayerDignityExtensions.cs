//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.Algorithm.DignityService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerDignityExtensions
{
    // The dignity a failed instance costs, less the armour shells' reduction.
    public static short DignityPenalty(this PlayerComponentBundle player, IDignityService dignityService,
        IEquipmentStatsService equipmentStatsService) =>
        player.ReducedDignityLoss(dignityService.GetDignityLoss(player.Level), equipmentStatsService);

    // The dignity giving up a started time-space costs, less the armour shells' reduction.
    public static short GiveUpDignityPenalty(this PlayerComponentBundle player, IDignityService dignityService,
        IEquipmentStatsService equipmentStatsService) =>
        player.ReducedDignityLoss(dignityService.GetGiveUpDignityLoss(player.Level), equipmentStatsService);

    // The dignity a death on a normal map costs, less the armour shells' reduction.
    public static short DeathDignityPenalty(this PlayerComponentBundle player, IDignityService dignityService,
        IEquipmentStatsService equipmentStatsService) =>
        player.ReducedDignityLoss(dignityService.GetDeathDignityLoss(player.Level), equipmentStatsService);

    private static short ReducedDignityLoss(this PlayerComponentBundle player, short loss,
        IEquipmentStatsService equipmentStatsService)
    {
        var reduction = Math.Clamp(equipmentStatsService.Resolve(player).DignityLossReduction, 0, 100);
        return (short)(loss * (100 - reduction) / 100);
    }

    public static bool CanCapture(this PlayerComponentBundle player) => player.DignityIcon < DignityType.Unqualified;

    public static bool CanBringMates(this PlayerComponentBundle player) => player.DignityIcon < DignityType.Failed;

    // Dignity never drops below the floor of the lowest band.
    public static async Task LoseDignityAsync(this PlayerComponentBundle player, IDignityService dignityService,
        IGameEventDispatcher gameEvents, short amount)
    {
        var (_, floor) = dignityService.GetDignity(DignityType.Failed);
        var lost = (short)Math.Min(amount, Math.Max(0, player.Dignity - floor));
        if (lost == 0)
        {
            if (amount > 0)
            {
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Red, Game18NConstString.DignityMinimum));
            }

            return;
        }

        var shownBefore = player.ShownIcon;
        var tierBefore = player.DignityIcon;
        player.Dignity -= lost;
        await player.SendPacketAsync(player.GenerateSayi(SayColorType.Red, Game18NConstString.DignityReduced, 4, -lost));
        await player.SendPacketAsync(player.GenerateFd());
        await player.ShowIconChangeAsync(shownBefore);
        if (player.DignityIcon > tierBefore)
        {
            await gameEvents.RaiseAsync(new DignityTierLostEvent(player));
        }
    }

    // The client is sent a gain in the same colour as a loss.
    public static async Task GainDignityAsync(this PlayerComponentBundle player, short amount)
    {
        if (player.Ladders.MaxDignity is not { } maximum)
        {
            return;
        }

        var gained = (short)Math.Min(amount, Math.Max(0, maximum - player.Dignity));
        if (gained == 0)
        {
            return;
        }

        var shownBefore = player.ShownIcon;
        player.Dignity += gained;
        await player.SendPacketAsync(player.GenerateSayi(SayColorType.Red, Game18NConstString.DignityIncreased, 4, gained));
        await player.SendPacketAsync(player.GenerateFd());
        await player.ShowIconChangeAsync(shownBefore);
    }

    // Unlike a gain, a restore is not announced; only the bar moves.
    public static async Task RestoreDignityAsync(this PlayerComponentBundle player)
    {
        if (player.Ladders.MaxDignity is not { } maximum)
        {
            return;
        }

        var shownBefore = player.ShownIcon;
        player.Dignity = Math.Max(player.Dignity, maximum);
        await player.SendPacketAsync(player.GenerateFd());
        await player.ShowIconChangeAsync(shownBefore);
    }
}
