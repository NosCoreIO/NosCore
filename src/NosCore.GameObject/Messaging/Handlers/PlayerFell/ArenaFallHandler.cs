//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.PlayerFell
{
    // A fall in an arena costs neither dignity nor reputation; the fighter is offered a paid revive
    // on the spot instead, and goes to the save point when the offer is left unanswered.
    [UsedImplicitly]
    [OnPlayerFellIn(MapInstanceType.ArenaInstance)]
    public sealed class ArenaFallHandler(IPlayerRevivalService playerRevivalService)
    {
        [UsedImplicitly]
        public async Task Handle(PlayerFellEvent evt)
        {
            await evt.Player.SendPacketAsync(evt.Player.GenerateStat());
            await evt.Player.SendPacketAsync(new DlgiPacket
            {
                YesPacket = new RevivalPacket { Type = RevivalType.InArena },
                NoPacket = new RevivalPacket { Type = RevivalType.AtSavePoint },
                Question = Game18NConstString.AskRevive,
            });
            playerRevivalService.ReviveAtSavePointUnlessAnswered(evt.Player);
        }
    }
}
