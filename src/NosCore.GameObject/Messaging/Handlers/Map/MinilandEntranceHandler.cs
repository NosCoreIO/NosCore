//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

#pragma warning disable 618 //TODO drop obsolete usage

namespace NosCore.GameObject.Messaging.Handlers.Map
{
    [UsedImplicitly]
    public sealed class MinilandEntranceHandler(IMinilandService minilandProvider)
    {
        private static readonly string WelcomeId = ((short)Game18NConstString.Welcome).ToString();

        [UsedImplicitly]
        public async Task Handle(MapInstanceEnteredEvent evt)
        {
            var miniland = minilandProvider.GetMinilandFromMapInstanceId(evt.MapInstance.MapInstanceId);
            if (miniland == null)
            {
                return;
            }

            var session = evt.ClientSession;
            if (miniland.OwnerId != session.Character.CharacterId)
            {
                // A miniland nobody wrote a message for holds the client's own Welcome line by its id, which
                // mlinfobr carries; the official server then leaves the visitor's msg empty instead of
                // showing the id as text.
                await session.SendPacketAsync(new MsgPacket
                {
                    Message = miniland.MinilandMessage == WelcomeId ? string.Empty : miniland.MinilandMessage
                });

                miniland.DailyVisitCount++;
                miniland.VisitCount++;
                await session.SendPacketAsync(miniland.GenerateMlinfobr());
                await session.SendPacketAsync(evt.MapInstance.GenerateMltobj());
            }
            else
            {
                await session.SendPacketAsync(miniland.GenerateMlinfo());
                await session.SendPacketAsync(session.Character.GenerateMlobjlst());
            }

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.TotalVisitors,
                4, miniland.VisitCount));

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.TodayVisitors,
                4, miniland.DailyVisitCount));
        }
    }
}
