//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.GameObject.Services.AuthService;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    [UsedImplicitly]
    [OnGuri(GuriPacketType.TextInput)]
    public sealed class MfaHandler(ICharacterListService characterList, IAuthHub authHub, IClock clock)
    {
        public const int MaxAttempts = 3;

        [UsedImplicitly]
        public async Task Handle(GuriPacketReceivedEvent evt)
        {
            var packet = evt.Packet;
            if (packet.Argument != 3 || packet.VisualId != 0)
            {
                return;
            }

            var session = evt.ClientSession;
            if (!session.AwaitsCode || session.Account.MfaSecret == null)
            {
                return;
            }

            if (await authHub.RedeemMfaCodeAsync(session.Account.Name, MfaCode.SliceOf(session.Account.MfaSecret, packet.Value, clock.GetCurrentInstant())))
            {
                session.Auth.MfaValidated = true;
                session.Life.TryFire(SessionTrigger.SignIn);
                await characterList.SendAsync(session);
                return;
            }

            session.Auth.FailedMfaAttempts++;
            await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.IncorrectPassword));
            if (session.Auth.FailedMfaAttempts >= MaxAttempts)
            {
                await session.DisconnectAsync();
                return;
            }

            await session.SendPacketAsync(new NosCore.Packets.ServerPackets.UI.GuriPacket
            {
                Type = GuriPacketType.TextInput,
                Argument = 3,
                EntityId = 0
            });
        }
    }
}
