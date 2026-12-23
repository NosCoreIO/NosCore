//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.SpecialistGaugeService;

// A skill as the caster's bar makes it, and the points it takes from the bar.
internal readonly record struct GaugeStrike(SkillInfo Skill, int Cost = 0, int SecondCost = 0)
{
    // The same line acting as another effect.
    public static BCardDto Turn(BCardDto line, BCardEffect effect, int firstData, int secondData = 0) => new()
    {
        BCardId = line.BCardId,
        SkillVNum = line.SkillVNum,
        Type = effect.Type(),
        SubType = effect.SubType(),
        FirstData = firstData,
        SecondData = secondData,
        AppliesToCaster = line.AppliesToCaster,
    };

    public static int Raise(int percent, int by) => percent * (100 + by) / 100;
}
