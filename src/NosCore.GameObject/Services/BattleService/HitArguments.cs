// __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NodaTime;
using NosCore.GameObject.Ecs.Interfaces;

using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

public record HitArguments()
{
    public long SkillId { get; set; }

    // A skill the caller has already checked the caster may use, cast instead of the one SkillId resolves to.
    public SkillDto? Skill { get; set; }

    // A non-player's basic attack, which a skill of its own sharing cast id 0 must not stand in for.
    public bool BasicAttack { get; set; }

    // The rank a partner learned the skill at, which picks the card each of its buffs causes.
    public SpPartnerRank PartnerSkillRank { get; set; }

    public IReadOnlyList<IAliveEntity>? ListedTargets { get; set; }

    // What the caller found the caster's cards leave of the cooldown, when it keeps the cooldown itself.
    public Duration? Cooldown { get; set; }

    // Where a dash puts its caster down once it goes off.
    public (short X, short Y)? LandingCell { get; set; }
}
