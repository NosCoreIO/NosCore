//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds
{
    public sealed class RainbowBattleKind : InstanceKind
    {
        public override MapInstanceType Type => MapInstanceType.RainbowBattleInstance;

        public override bool PlayersCompete => true;
    }
}
