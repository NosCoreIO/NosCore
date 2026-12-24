//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.RainbowBattleService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.RainbowBattle
{
    // The sign-up answer, and the capture and rescue bars coming back once full.
    [UsedImplicitly]
    [OnGuri(GuriPacketType.RainbowBattleRegistration)]
    [OnGuri(GuriPacketType.RainbowBattleCapture)]
    [OnGuri(GuriPacketType.RainbowBattleUnfreeze)]
    public sealed class RainbowBattleGuriHandler(IRainbowBattleService rainbowBattleService,
        IRainbowBattleFieldService rainbowBattleField)
    {
        [UsedImplicitly]
        public Task Handle(GuriPacketReceivedEvent evt)
        {
            var session = evt.ClientSession;
            return evt.Packet switch
            {
                { Type: GuriPacketType.RainbowBattleRegistration } => rainbowBattleService.RegisterAsync(session),
                { Type: GuriPacketType.RainbowBattleCapture, Argument: { } crystalId } when session.HasPlayerEntity =>
                    rainbowBattleField.CompleteCaptureAsync(session.Character, crystalId),
                { Type: GuriPacketType.RainbowBattleUnfreeze, Argument: { } frozenId } when session.HasPlayerEntity =>
                    rainbowBattleField.CompleteRescueAsync(session.Character, frozenId),
                _ => Task.CompletedTask,
            };
        }
    }
}
