//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds
{
    public sealed class InstantCombatKind : InstanceKind
    {
        public override MapInstanceType Type => MapInstanceType.InstantCombatInstance;

        public override bool CountsRunDamage => true;

        // The fight pays in prizes between its waves.
        public override bool DropsItems => false;
    }
}
