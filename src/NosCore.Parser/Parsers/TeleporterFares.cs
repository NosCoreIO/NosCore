//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;

namespace NosCore.Parser.Parsers
{
    // What each teleport menu charges and asks of the player, as its buttons and the NPC's lines name it.
    public static class TeleporterFares
    {
        public const short CelestialLairJourneyDialog = 540;
        public const short VolunteerDialog = 554;
        public const short RunePieceVNum = 5919;

        public const byte VolunteerChampionLevel = 60;

        // The champion area menus answer champions only, and the volunteers' guard asks for more.
        public static byte MinimumHeroLevel(NrunRunnerType? runner, short? npcDialog) => runner switch
        {
            NrunRunnerType.MoveToMap when npcDialog is VolunteerDialog => VolunteerChampionLevel,
            NrunRunnerType.MoveToMap => 1,
            _ => 0,
        };

        public static (long Gold, short? ItemVNum) Of(NrunRunnerType? runner, short index, short? npcDialog) => runner switch
        {
            NrunRunnerType.Teleport => (1000L * index, null),
            NrunRunnerType.TeleportActV => (5000L * index, null),
            NrunRunnerType.GoToWeddingGazebo => (500, null),
            NrunRunnerType.MoveToMap when npcDialog is CelestialLairJourneyDialog or VolunteerDialog => (25_000, null),
            NrunRunnerType.GoToGrenigasTemple => (0, RunePieceVNum),
            _ => (0, null),
        };
    }
}
