//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;


namespace NosCore.PacketHandlers.Game
{
    public class TitEqPacketHandler(IBattleStatsProvider battleStatsProvider, IVitalityService vitalityService,
        IGameEventDispatcher gameEvents) : PacketHandler<TitEqPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(TitEqPacket titEqPacket, ClientSession session)
        {
            var visibility = titEqPacket.Mode == TitEqPacketType.ToggleVisibility;
            var toggled = visibility
                ? session.Character.ToggleTitleVisibility(titEqPacket.TitleId)
                : session.Character.ToggleTitleEffect(titEqPacket.TitleId);
            if (!toggled)
            {
                return;
            }

            await session.SendPacketAsync(I18NPackets.Infoi(visibility ? Game18NConstString.TitleChangedOrHidden : Game18NConstString.TitleEffectChangedOrDeactivated));
            await session.Character.MapInstance.SendPacketAsync(session.Character.GenerateTitInfo());
            await session.Character.SendPacketAsync(session.Character.GenerateTitle());
            if (!visibility)
            {
                vitalityService.Refresh(session.Character);
                await session.SendPacketAsync(session.Character.GenerateStat());
                await session.SendPacketAsync(session.Character.GenerateSc(battleStatsProvider));
                await gameEvents.RaiseAsync(new MovementConditionChangedEvent(session.Character));
            }
        }
    }
}
