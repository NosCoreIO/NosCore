//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ComplimentService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Game
{
    public class ComplPacketHandler(IComplimentService complimentService)
        : PacketHandler<ComplPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(ComplPacket packet, ClientSession session)
        {
            var character = session.Character;
            switch (await complimentService.ComplimentAsync(character, packet.CharacterId))
            {
                case Complimented(var target):
                    await session.SendPacketAsync(character.GenerateSayi2(SayColorType.Green, Game18NConstString.HaveCommendedPercentZero, 1, target.Name));
                    await target.SendPacketAsync(target.GenerateSayi2(SayColorType.Green, Game18NConstString.HaveBeenCommendedByPercentZero, 1, character.Name));
                    await target.MapInstance.SendPacketAsync(new ServerComplPacket { VisualId = target.CharacterId, Compliment = target.Compliment });
                    return;

                case ComplimentTooSoon(var minutesToWait):
                    await session.SendPacketAsync(character.GenerateSayi(SayColorType.Red, Game18NConstString.CantCommendNow,
                        4, minutesToWait));
                    return;

                case ComplimentOutcome.NoTarget:
                    return;

                case ComplimentOutcome refusal:
                    await session.SendPacketAsync(character.GenerateSayi(SayColorType.Red, refusal switch
                    {
                        ComplimentOutcome.InGlacernon => Game18NConstString.CannotLeadInGlacernon,
                        ComplimentOutcome.LevelTooLow => Game18NConstString.OnlyPlayersAboveLevelThirtyLead,
                        _ => Game18NConstString.CanOnlyLeadOncePerDayAndAccount,
                    }));
                    return;
            }
        }
    }
}
