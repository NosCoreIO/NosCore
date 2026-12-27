//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.Map
{
    [UsedImplicitly]
    public sealed class MinilandEntranceHandler(IMinilandService minilandProvider, ISessionRegistry sessionRegistry)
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
                // mlinfobr carries; the visitor's msg is then left empty instead of showing the id as text.
#pragma warning disable CS0618
                await session.SendPacketAsync(new MsgPacket
                {
                    Message = miniland.MinilandMessage == WelcomeId ? string.Empty : miniland.MinilandMessage
                });
#pragma warning restore CS0618

                miniland.DailyVisitCount++;
                miniland.VisitCount++;
                if (sessionRegistry.GetSessionByCharacterId(miniland.OwnerId) is { } owner)
                {
                    await owner.SendPacketAsync(miniland.GenerateMlvisit());
                }

                await session.SendPacketAsync(miniland.GenerateMlinfobr());
                await session.SendPacketAsync(evt.MapInstance.GenerateMltobj());
            }
            else
            {
                await session.SendPacketAsync(miniland.GenerateMlinfo());
                await session.SendPacketAsync(session.Character.GenerateMlobjlst(
                    minilandProvider.GetInstalledObjects(session.Character.CharacterId)));
            }

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.TotalVisitors,
                4, miniland.VisitCount));

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.TodayVisitors,
                4, miniland.DailyVisitCount));
        }
    }
}
