//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// A player's part in a Dodge Meteor raid. LeavesAt is set from the meteor that took their last HP until they are
// moved out, and Rewarded once the raid has paid them.
public readonly record struct MeteorDodger(Instant? LeavesAt = null, bool Rewarded = false);
