//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.BattleService.DamageSteps;

// One step of the damage formula. Where it stands is written in DamageFormula, and its Description is what
// documentation/damage-formula.verified.md says about it.
public interface IDamageStep
{
    void Apply(DamageRoll roll);
}
