//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.MateService;

public interface IPartnerStarterGearService
{
    /// <summary>Dresses a partner that has just joined in the weapon and armour its kind starts with.</summary>
    void Dress(PlayerComponentBundle owner, Mate partner);
}
