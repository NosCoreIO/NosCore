//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Battle
{
    // Skills the server casts on its own when a situation arises, or follows with a rule of their own.
    public enum SkillTrigger : byte
    {
        None = 0,
        HuntingFalconAttack = 1,
        Meditation = 2,
        CastLine = 3,
        ReelIn = 4
    }
}
