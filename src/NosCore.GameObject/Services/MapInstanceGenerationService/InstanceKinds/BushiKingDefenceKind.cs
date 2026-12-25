//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds
{
    public sealed class BushiKingDefenceKind : MiniRaidKind
    {
        public override MapInstanceType Type => MapInstanceType.BushiKingDefenceInstance;

        public override byte? WalkingSpeed(byte classSpeed) => (byte)(classSpeed + 1);
    }
}
