//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;

namespace NosCore.GameObject.Services.BattleService.Model;

// The second form of a specialist, worn for as long as a card holding its line is borne. Owns tells, from the
// skill that opens the form, whether another skill of the specialist can only be cast in it.
public sealed record SpecialistStance(BCardEffect Line, short Morph, Func<SkillDto, SkillDto, bool> Owns)
{
    public static readonly SpecialistStance Dragon = new(BCardEffect.DragonStance, 30,
        (opening, skill) => skill.CastId > opening.CastId);

    public static readonly SpecialistStance BrownBear = new(BCardEffect.SummonSkillTransformIntoBrownBear, 43,
        (opening, skill) => skill.Class != opening.Class);

    private static readonly SpecialistStance[] All = [Dragon, BrownBear];

    public static SpecialistStance? HeldBy(IEnumerable<BCardDto> lines) =>
        lines.Select(line => All.FirstOrDefault(stance => stance.Line == line.Effect())).FirstOrDefault(stance => stance != null);
}
