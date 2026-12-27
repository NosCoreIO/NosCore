//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Miniland;
using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.GameObject.Services.BroadcastService;

namespace NosCore.GameObject.Services.MinilandService
{
    public class Miniland : MinilandDto
    {
        public const byte DefaultMaxVisitors = 10;

        // The owner is not counted: the client only says how many people are allowed in.
        public byte MaxVisitors { get; set; } = DefaultMaxVisitors;

        public Guid MapInstanceId { get; set; }

        public string? CharacterName { get; set; }

        // The world maps' doors into the miniland.
        public IReadOnlyList<PortalDto> Entrances { get; set; } = [];

        public bool IsFull(ISessionRegistry sessionRegistry) =>
            sessionRegistry.GetClientSessionsByMapInstance(MapInstanceId).Characters().Count(p => p.CharacterId != OwnerId) >= MaxVisitors;

        public MlvisitPacket GenerateMlvisit() => new()
        {
            TotalVisits = VisitCount,
            DailyVisits = DailyVisitCount,
            Unknown = MaxVisitors
        };

        public MlInfoBrPacket GenerateMlinfobr()
        {
            return new MlInfoBrPacket
            {
                MinilandMusicId = 3800,
                Name = CharacterName,
                MinilandMessage = MinilandMessage,
                DailyVisitCount = DailyVisitCount,
                Unknown2 = MaxVisitors,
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
                Unknown3 = MaxVisitors,
                MinilandPoint = MinilandPoint,
                MinilandState = State,
                MinilandWelcomeMessage = MinilandMessage ?? ((short)Game18NConstString.Welcome).ToString(),
                WelcomeMusicInfo2 = WelcomeMusicInfo
            };
        }
    }
}
