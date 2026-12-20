//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Miniland;
using System;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.MinilandService
{
    public class Miniland : MinilandDto
    {
        public Guid MapInstanceId { get; set; }

        public string? CharacterName { get; set; }

        // The world maps' doors into the miniland.
        public IReadOnlyList<PortalDto> Entrances { get; set; } = [];

        public MlInfoBrPacket GenerateMlinfobr()
        {
            return new MlInfoBrPacket
            {
                MinilandMusicId = 3800,
                Name = CharacterName,
                MinilandMessage = MinilandMessage,
                DailyVisitCount = DailyVisitCount,
                Unknown2 = 10,
                VisitCount = VisitCount
            };
        }

        public MlinfoPacket GenerateMlinfo()
        {
            return new MlinfoPacket
            {
                WelcomeMusicInfo = WelcomeMusicInfo,
                DailyVisitCount = DailyVisitCount,
                VisitCount = VisitCount,
                Unknown2 = 100,
                Unknown3 = 10,
                MinilandPoint = MinilandPoint,
                MinilandState = State,
                MinilandWelcomeMessage = MinilandMessage ?? ((short)Game18NConstString.Welcome).ToString(),
                WelcomeMusicInfo2 = WelcomeMusicInfo
            };
        }
    }
}
