//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.ExtraVitalsService;

public sealed class ExtraVitalsService : IExtraVitalsService
{
    public async Task<bool> FillAsync(PlayerComponentBundle player, IReadOnlyCollection<BCardDto> bCards)
    {
        // Traces hold the extra HP to whole hundredths of the maximum and to the HP left; the extra MP to a plain percentage.
        var hp = Fill(player.ExtraHp, bCards, BCardEffect.HpmpReceiveAdditionalHp,
            percent => Math.Min(player.Hp, player.MaxHp / 100 * percent));
        var mp = Fill(player.ExtraMp, bCards, BCardEffect.HpmpReceiveAdditionalMp,
            percent => (int)((long)player.MaxMp * percent / 100));
        if (hp == player.ExtraHp && mp == player.ExtraMp)
        {
            return false;
        }

        player.ExtraHp = hp;
        player.ExtraMp = mp;
        await player.SendPacketAsync(player.GenerateExtraVitals());
        return true;
    }

    public async Task<int> CoverHpAsync(IAliveEntity target, int damage)
    {
        if (damage <= 0 || target is not PlayerComponentBundle { ExtraHp: > 0 } player)
        {
            return 0;
        }

        var (left, covered) = Spend(player.ExtraHp, damage);
        player.ExtraHp = left;
        await player.SendPacketAsync(player.GenerateExtraVitals());
        return covered;
    }

    public int MpCoverage(PlayerComponentBundle player, int cost) => Spend(player.ExtraMp, Math.Max(0, cost)).Covered;

    public async Task<int> CoverMpAsync(PlayerComponentBundle player, int cost)
    {
        if (player.ExtraMp <= 0)
        {
            return 0;
        }

        var (left, covered) = Spend(player.ExtraMp, Math.Max(0, cost));
        player.ExtraMp = left;
        await player.SendPacketAsync(player.GenerateExtraVitals());
        return covered;
    }

    private static int Fill(int pool, IEnumerable<BCardDto> bCards, BCardEffect effect, Func<int, int> limit) =>
        bCards.Where(b => b.Effect() == effect)
            .Aggregate(pool, (current, b) => Math.Max(current, Math.Min(current + b.FirstData, limit(b.SecondData))));

    // Per traces a pool pays six points for every five it covers, and one that runs out covers four for every five it had left.
    private static (int Left, int Covered) Spend(int pool, int amount)
    {
        var price = amount * 6L / 5;
        return pool >= price
            ? ((int)(pool - price), amount)
            : (0, amount - (int)((amount * 5L - pool * 4L) / 5));
    }
}
