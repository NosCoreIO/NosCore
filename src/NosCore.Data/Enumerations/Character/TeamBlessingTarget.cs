//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Enumerations.Character
{
    // Who receives a NosMate team blessing's card: the third BUFF column of team.dat.
    public enum TeamBlessingTarget : byte
    {
        Everyone = 0,
        Character = 1,
        Pet = 2,
        Partner = 3,
        NosMates = 4
    }
}
