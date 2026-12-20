//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Map;

namespace NosCore.GameObject.Services.MapInstanceGenerationService.InstanceKinds
{
    public sealed class LandOfDeathKind : InstanceKind
    {
        public override MapInstanceType Type => MapInstanceType.LodInstance;

        // Anyone may pick up what falls in the Land of Death, and everyone hears who did.
        public override bool ReservesDrops => false;

        public override bool AnnouncesPickups => true;
    }
}
