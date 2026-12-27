//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BankService;
using NosCore.Core.Configuration;
using Microsoft.Extensions.Options;
using System;
using System.Threading.Tasks;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;

namespace NosCore.PacketHandlers.Command
{
    public class SetBankGoldPacketHandler(IOptions<WorldConfiguration> worldConfiguration) : PacketHandler<SetBankGoldPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SetBankGoldPacket packet, ClientSession session)
        {
            session.Character.BankGold = Math.Clamp(packet.BankGold, 0, worldConfiguration.Value.MaxBankGoldAmount);
            return session.SendPacketAsync(session.Character.GenerateBankBalance());
        }
    }
}
