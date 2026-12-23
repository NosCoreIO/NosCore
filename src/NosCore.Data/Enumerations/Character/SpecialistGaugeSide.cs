//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Character
{
    // Which of a bar's two values a step looks at. Only the gravity bar has a second one.
    public enum SpecialistGaugeSide : byte
    {
        First = 0,
        Second = 1,
        Balanced = 2,
    }
}
