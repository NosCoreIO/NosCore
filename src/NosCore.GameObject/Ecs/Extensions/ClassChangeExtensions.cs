//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Ecs.Extensions
{
    public static class ClassChangeExtensions
    {
        public const byte AdventurerMaxJobLevel = 20;
        public const byte ClassChangeMinimumLevel = 15;

        public static bool HasClassChangeLevels(this PlayerComponentBundle player) =>
            player.Level >= ClassChangeMinimumLevel && player.JobLevel >= AdventurerMaxJobLevel;
    }
}
