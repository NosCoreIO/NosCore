//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // The champion area travel menus; the option names the destination map.
    [UsedImplicitly]
    public sealed class MoveToMapHandler(IMapChangeService mapChangeService, List<TeleporterDto> teleporters)
        : NpcTeleportHandler(mapChangeService, teleporters)
    {
        public const short CelestialLairJourneyDialog = 540;
        public const short VolunteerDialog = 554;
        public const long Fare = 25_000;
        public const byte VolunteerChampionLevel = 60;

        public override NrunRunnerType Runner => NrunRunnerType.MoveToMap;

        protected override long Cost(NpcComponentBundle npc, short index) =>
            npc.Dialog is CelestialLairJourneyDialog or VolunteerDialog ? Fare : 0;

        protected override async Task<bool> MayTravelAsync(ClientSession session, NpcComponentBundle npc)
        {
            var character = session.Character;
            if (character.HeroLevel == 0)
            {
                return false;
            }

            if (npc.Dialog == VolunteerDialog && character.HeroLevel < VolunteerChampionLevel)
            {
                await session.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.ChampionLevelRequirement,
                });
                return false;
            }

            return true;
        }
    }
}
