//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Algorithm.ReputationService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Networking;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.Enumerations;
using NosCore.Data.Enumerations.Buff;
using System;
using System.Linq;

namespace NosCore.GameObject.Ecs.Extensions;

public static class ReputationExtensions
{
    public static async Task<bool> MayGainReputationAsync(this PlayerComponentBundle player, IPenaltyService penaltyService) =>
        !await penaltyService.IsRunningAsync(player.AccountId, PenaltyType.BlockRep);

    // Nothing is given while a BlockRep penalty runs on the account.
    public static async Task<bool> GainReputationAsync(this PlayerComponentBundle player, IPenaltyService penaltyService,
        long amount)
    {
        if (amount <= 0 || !await player.MayGainReputationAsync(penaltyService))
        {
            return false;
        }

        await player.OnPlayersMapAsync(() => player.SetReputationAsync(player.Reputation + amount));
        return true;
    }

    public static async Task SetReputationAsync(this PlayerComponentBundle player, long reputation)
    {
        var delta = reputation - player.Reputation;
        player.Update((ref ReputationComponent record) => record = record with
        {
            Reputation = reputation,
            MonthlyReputation = record.MonthlyReputation + Math.Max(0, delta),
        });
        await player.SendPacketAsync(player.GenerateFd());
        if (delta != 0)
        {
            await player.SendPacketAsync(player.GenerateSayi(delta > 0 ? SayColorType.Green : SayColorType.Red,
                delta > 0 ? Game18NConstString.ReputationIncreased : Game18NConstString.ReputationReduced, 4, Math.Abs(delta)));
        }
        await player.MapInstance.SendPacketAsync(player.GenerateIn());
    }

    // It leaves the month's ranking too, or two players defeating each other in turn would both climb without end.
    public static void LoseReputationToKiller(this PlayerComponentBundle player, long amount) =>
        player.Update((ref ReputationComponent record) => record = record with
        {
            Reputation = record.Reputation - amount,
            MonthlyReputation = Math.Max(0, record.MonthlyReputation - amount),
        });

    // Type 85 subtypes 21 and 22 on worn gear change the reputation a PvP death costs by a percentage.
    public static long PvpDeathReputationLoss(this PlayerComponentBundle player, IReputationService reputationService,
        IEquipmentStatsService equipmentStatsService)
    {
        var change = equipmentStatsService.Resolve(player).BCards.Sum(card => card.Effect() switch
        {
            BCardEffect.OnDeathIncreaseRepLost => card.FirstData,
            BCardEffect.OnDeathReduceRepLost => -card.FirstData,
            _ => 0,
        });
        return reputationService.GetPvpDeathLoss(player.Reputation, player.Level) * Math.Max(0, 100 + change) / 100;
    }

    // The others on the map only learn of a new reputation or dignity icon from a fresh `in`.
    public static async Task ShowIconChangeAsync(this PlayerComponentBundle player, ExtendedReputationType shownBefore)
    {
        if (player.ShownIcon == shownBefore || player.MapInstance is not { } map || player.Channel is not { } channel)
        {
            return;
        }

        await map.SendPacketAsync(player.GenerateIn(), new EveryoneBut(channel.Id));
    }
}
