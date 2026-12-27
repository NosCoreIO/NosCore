//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds
{
    public sealed class DodgeMeteorKind : MiniRaidKind
    {
        public override MapInstanceType Type => MapInstanceType.DodgeMeteorInstance;

        public override bool PlayersCompete => true;

        public override byte? WalkingSpeed(byte classSpeed) => 11;
    }
}
