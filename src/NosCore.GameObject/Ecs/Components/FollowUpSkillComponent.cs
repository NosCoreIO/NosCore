//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// The follow-up skill a cast has just made usable (0 when none), when that chance runs out and how many more the
// chain may offer after it (null when it has no limit).
public record struct FollowUpSkillComponent(short FollowUpSkillVnum, Instant FollowUpExpiresAt, int? FollowUpsLeft);
