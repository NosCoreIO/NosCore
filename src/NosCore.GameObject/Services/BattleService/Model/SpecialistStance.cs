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

// Another form of a specialist, worn for as long as a card holding its line is borne. Look reads that line, and
// Owns tells, from the skill that opens the form, whether another skill of the specialist can only be cast in it.
// A form without it has no skills of its own.
public sealed record SpecialistStance(BCardEffect Line, Func<BCardDto, int> Look, Func<SkillDto, SkillDto, bool>? Owns = null)
{
    public static readonly SpecialistStance Dragon = new(BCardEffect.DragonStance, _ => 30,
        (opening, skill) => skill.CastId > opening.CastId);

    public static readonly SpecialistStance BrownBear = new(BCardEffect.SummonSkillTransformIntoBrownBear, _ => 43,
        (opening, skill) => skill.Class != opening.Class);

    // The client draws a look of 1000000 + a monster vnum as that monster.
    public static readonly SpecialistStance Leopard = new(BCardEffect.TransformChance, line => 1_000_000 + line.SecondData);

    // A bear that turns into a leopard keeps the bear's card.
    private static readonly SpecialistStance[] All = [Leopard, Dragon, BrownBear];

    public static SpecialistStance? HeldBy(IEnumerable<BCardDto> lines) =>
        lines.Select(Of).OfType<SpecialistStance>().MinBy(stance => Array.IndexOf(All, stance));

    public static int? LookOf(IReadOnlyCollection<BCardDto> lines) =>
        HeldBy(lines) is { } held ? held.Look(lines.First(line => Of(line) == held)) : null;

    private static SpecialistStance? Of(BCardDto line) => All.FirstOrDefault(stance => stance.Line == line.Effect());
}
