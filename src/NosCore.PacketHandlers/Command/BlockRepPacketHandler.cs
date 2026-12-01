//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class BlockRepPacketHandler(IPenaltyService penaltyService, IGameLanguageLocalizer gameLanguageLocalizer, IClock clock)
        : PacketHandler<BlockRepPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(BlockRepPacket blockRepPacket, ClientSession session)
        {
            var account = await penaltyService.FindAccountAsync(blockRepPacket.Name, session.Character.ServerId);
            if (account == null)
            {
                await session.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.UnknownCharacter });
                return;
            }

            if (!penaltyService.MayPunish(session.Account, account))
            {
                await session.SendPacketAsync(session.Character.GenerateSay(
                    gameLanguageLocalizer[LanguageKey.CANNOT_PUNISH_ACCOUNT, session.Account.Language], SayColorType.Red));
                return;
            }

            await penaltyService.GiveAsync(account.AccountId, PenaltyType.BlockRep,
                clock.GetCurrentInstant().Plus(Duration.FromMinutes(blockRepPacket.Minutes)), blockRepPacket.Reason ?? string.Empty,
                session.Character.Name);
            await session.SendPacketAsync(new Msgi2Packet
            {
                Type = MessageType.Default,
                Message = Game18NConstString.HasBeenPunished,
                ArgumentType = 3,
                Game18NArguments = { blockRepPacket.Name ?? string.Empty, blockRepPacket.Minutes },
            });
        }
    }
}
