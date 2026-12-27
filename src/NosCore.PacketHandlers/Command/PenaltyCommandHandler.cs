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
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.Enumerations;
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
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.UnknownCharacter));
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
            await session.SendPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.HasBeenPunished,
                3, packet.Name ?? string.Empty, packet.Minutes));
        }
    }

    public abstract class LiftPenaltyHandler<TPacket>(IPenaltyService penaltyService, IGameLanguageLocalizer gameLanguageLocalizer,
            PenaltyType penalty)
        : PenaltyCommandHandler<TPacket>(penaltyService, gameLanguageLocalizer) where TPacket : CommandPacket, ICharacterCommandPacket
    {
        protected override async Task ApplyAsync(TPacket packet, AccountDto account, ClientSession session)
        {
            if (await PenaltyService.LiftAsync(account.AccountId, penalty))
            {
                await session.ConfirmAsync(GameLanguageLocalizer, packet, packet.Name);
                return;
            }

            await session.SendPacketAsync(session.Character.GenerateSay(
                GameLanguageLocalizer[LanguageKey.NO_PENALTY_TO_LIFT, session.Account.Language, packet.Name ?? string.Empty], SayColorType.Yellow));
        }
    }
}
