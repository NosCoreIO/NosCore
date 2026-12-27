//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Networking;
using NosCore.Data.Enumerations.Character;

namespace NosCore.GameObject.Services.MateService;

public interface IMateVitalityService
{
    // Works out the maximum HP and MP of a mate that is out from its level, the cards it holds and its gear, and shows its owner a change.
    Task RefreshAsync(MateComponentBundle mate);
}

public sealed class MateVitalityService(IBuffService buffService, ICardCatalog cardCatalog, IPartnerSkillCatalog partnerSkillCatalog)
    : IMateVitalityService, ISingletonService
{
    public async Task RefreshAsync(MateComponentBundle mate)
    {
        if (mate.OwnerOnMap() is { } wearer)
        {
            mate.Mate.TakeGearEffects(wearer.Inventory, cardCatalog);
        }

        var (maxHp, maxMp) = MaximaOf(mate.Mate, buffService.GetActiveBuffs(mate));
        if (mate.MaxHp == maxHp && mate.MaxMp == maxMp)
        {
            return;
        }

        mate.MaxHp = maxHp;
        mate.MaxMp = maxMp;
        mate.Hp = Math.Min(mate.Hp, maxHp);
        mate.Mp = Math.Min(mate.Mp, maxMp);

        if (mate.OwnerOnMap() is not { } owner)
        {
            return;
        }

        await owner.SendPacketAsync(mate.Mate.GeneratePst());
        await owner.SendPacketAsync(mate.Mate.GenerateSheet(owner.Inventory, partnerSkillCatalog));
    }

    public static (int Hp, int Mp) MaximaOf(Mate mate, IEnumerable<BuffInstance> buffs)
    {
        var totals = new VitalityTotals();
        foreach (var card in buffs.SelectMany(buff => buff.BCards).Concat(mate.GearBCards))
        {
            BCardEffectDispatch.ApplyVitality(new BCardLineContext<VitalityTotals>(totals, card, mate.Level));
        }

        return (Raised(mate.MaxHp, totals.Hp, totals.HpPercent), Raised(mate.MaxMp, totals.Mp, totals.MpPercent));
    }

    private static int Raised(int maximum, int points, int percent) =>
        maximum <= 0 ? maximum : (int)Math.Clamp((maximum + points) * (100L + percent) / 100, 1, int.MaxValue);
}
