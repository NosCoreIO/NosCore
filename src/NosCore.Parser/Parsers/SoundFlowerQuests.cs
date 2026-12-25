//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Parser.Parsers
{
    // Every quest a recorded time-space Sound Flower held (eight, spread from 214 to 823) is one of these:
    // a hunt or a collection for a narrow band of levels that belongs to no line, person or script. The rest of the range is taken to
    // work the same. The rookie hunts (100-118) end below level 20, where the first such time-space opens.
    public static class SoundFlowerQuests
    {
        private const short First = 200;
        private const short Last = 867;

        public static bool Contains(short questId) => questId is >= First and <= Last;
    }
}
