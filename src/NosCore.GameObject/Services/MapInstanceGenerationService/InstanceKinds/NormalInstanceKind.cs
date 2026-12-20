//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds
{
    // A private copy of an ordinary map, such as a miniland or a ship's deck.
    public sealed class NormalInstanceKind : InstanceKind
    {
        public override MapInstanceType Type => MapInstanceType.NormalInstance;
    }
}
