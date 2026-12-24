//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds
{
    public sealed class RaidKind : InstanceKind
    {
        public override MapInstanceType Type => MapInstanceType.RaidInstance;

        public override bool RespawnsMonsters => false;

        public override bool CountsRunDamage => true;

        public override bool ReadiesMateSkillsOnLeaving => true;
    }
}
