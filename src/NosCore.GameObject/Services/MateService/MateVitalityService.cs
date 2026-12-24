//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;
using NosCore.Data.Enumerations.Character;

namespace NosCore.GameObject.Services.MateService;

public interface IMateVitalityService
{
    // Works out the maximum HP and MP of a mate that is out from its level and the cards it holds, and shows its owner a change.
    Task RefreshAsync(MateComponentBundle mate);
}

public sealed class MateVitalityService(IBuffService buffService, IPartnerSkillCatalog partnerSkillCatalog)
    : IMateVitalityService, ISingletonService
{
    public async Task RefreshAsync(MateComponentBundle mate)
    {
        var totals = new VitalityTotals();
        foreach (var card in buffService.GetActiveBuffs(mate).SelectMany(buff => buff.BCards))
        {
            BCardEffectDispatch.ApplyVitality(new BCardLineContext<VitalityTotals>(totals, card, mate.Level));
        }

        var maxHp = Raised(mate.Mate.MaxHp, totals.Hp, totals.HpPercent);
        var maxMp = Raised(mate.Mate.MaxMp, totals.Mp, totals.MpPercent);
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
        await owner.SendPacketAsync(mate.Mate.MateType == MateType.Pet
            ? mate.Mate.GenerateScp()
            : mate.Mate.GenerateScn(owner.Inventory, partnerSkillCatalog));
    }

    private static int Raised(int maximum, int points, int percent) =>
        maximum <= 0 ? maximum : (int)Math.Clamp((maximum + points) * (100L + percent) / 100, 1, int.MaxValue);
}
