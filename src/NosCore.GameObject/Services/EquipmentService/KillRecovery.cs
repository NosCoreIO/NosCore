//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.EquipmentService;

// What the weapon shells give back each time their wearer kills a monster.
public readonly record struct KillRecovery(int Hp = 0, int Mp = 0, int SpPoints = 0)
{
    public bool IsEmpty => Hp == 0 && Mp == 0 && SpPoints == 0;
}
