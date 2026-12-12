//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public abstract class PenaltyCommandHandler<TPacket>(IPenaltyService penaltyService, IGameLanguageLocalizer gameLanguageLocalizer)
        : PacketHandler<TPacket>, IWorldPacketHandler where TPacket : PacketBase, ICharacterCommandPacket
    {
        protected IPenaltyService PenaltyService { get; } = penaltyService;

        protected IGameLanguageLocalizer GameLanguageLocalizer { get; } = gameLanguageLocalizer;

        public sealed override async Task ExecuteAsync(TPacket packet, ClientSession session)
        {
            var account = await PenaltyService.FindAccountAsync(packet.Name, session.Character.ServerId);
            if (account == null)
            {
                await session.SendPacketAsync(new InfoiPacket { Message = Game18NConstString.UnknownCharacter });
                return;
            }

            if (!PenaltyService.MayPunish(session.Account, account))
            {
                await session.SendPacketAsync(session.Character.GenerateSay(
                    GameLanguageLocalizer[LanguageKey.CANNOT_PUNISH_ACCOUNT, session.Account.Language], SayColorType.Red));
                return;
            }

            await ApplyAsync(packet, account, session);
        }

        protected abstract Task ApplyAsync(TPacket packet, AccountDto account, ClientSession session);
    }

    public abstract class TimedPenaltyHandler<TPacket>(IPenaltyService penaltyService, IGameLanguageLocalizer gameLanguageLocalizer,
            IClock clock, PenaltyType penalty)
        : PenaltyCommandHandler<TPacket>(penaltyService, gameLanguageLocalizer) where TPacket : PacketBase, ITimedPenaltyPacket
    {
        protected override async Task ApplyAsync(TPacket packet, AccountDto account, ClientSession session)
        {
            await PenaltyService.GiveAsync(account.AccountId, penalty,
                clock.GetCurrentInstant().Plus(Duration.FromMinutes(packet.Minutes)), packet.Reason ?? string.Empty,
                session.Character.Name);
            await session.SendPacketAsync(new Msgi2Packet
            {
                Type = MessageType.Default,
                Message = Game18NConstString.HasBeenPunished,
                ArgumentType = 3,
                Game18NArguments = { packet.Name ?? string.Empty, packet.Minutes },
            });
        }
    }

    public abstract class LiftPenaltyHandler<TPacket>(IPenaltyService penaltyService, IGameLanguageLocalizer gameLanguageLocalizer,
            PenaltyType penalty)
        : PenaltyCommandHandler<TPacket>(penaltyService, gameLanguageLocalizer) where TPacket : PacketBase, ICharacterCommandPacket
    {
        protected override Task ApplyAsync(TPacket packet, AccountDto account, ClientSession session) =>
            PenaltyService.LiftAsync(account.AccountId, penalty);
    }
}
