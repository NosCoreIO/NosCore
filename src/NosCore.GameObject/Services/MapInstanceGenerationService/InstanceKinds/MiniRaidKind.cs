//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds
{
    // The mini-raids are played in a monster's look, with the raid's own buttons and nothing of one's own.
    public abstract class MiniRaidKind : InstanceKind
    {
        public override bool AllowsSkills => false;

        public override bool AllowsTransforming => false;

        public override bool AllowsItems => false;

        public override bool KeepsTeamAway => true;

        public abstract override byte? WalkingSpeed(byte classSpeed);
    }
}
