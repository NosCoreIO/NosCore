//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemInfoService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Packets.ClientPackets.Specialists;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Inventory
{
    public class SpTransformPacketHandler(ISpecialistTransformationService specialistTransformationService,
            IItemInfoService itemInfoService, IBattleStatsProvider battleStatsProvider, IEquipmentStatsService equipmentStats)
        : PacketHandler<SpTransformPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SpTransformPacket spTransformPacket, ClientSession clientSession)
        {
            return spTransformPacket.Type == SlPacketType.ChangePoints
                ? SpendPointsAsync(spTransformPacket, clientSession)
                : ToggleAsync(spTransformPacket, clientSession);
        }

        private async Task ToggleAsync(SpTransformPacket packet, ClientSession clientSession)
        {
            var result = await specialistTransformationService.ToggleAsync(clientSession,
                packet.Type == SlPacketType.WearSpAndTransform);
            if (result.Refusal() is { } refusal)
            {
                await clientSession.SendPacketAsync(refusal);
            }
        }

        private async Task SpendPointsAsync(SpTransformPacket packet, ClientSession clientSession)
        {
            var result = await specialistTransformationService.SpendPointsAsync(clientSession, packet.TransportId,
                packet.SpecialistDamage ?? 0, packet.SpecialistDefense ?? 0, packet.SpecialistElement ?? 0,
                packet.SpecialistHP ?? 0);
            switch (result)
            {
                case SpecialistPointsOutcome.CardNotWorn:
                    await clientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SpecialistCardMustBeEquipped));
                    break;
                case SpecialistPointsSpent(var card):
                    await clientSession.SendPacketAsync(itemInfoService.GenerateInfo(card, equipmentStats.SpecialistLevelBoost(clientSession.Character)));
                    await clientSession.SendPacketAsync(clientSession.Character.GenerateSc(battleStatsProvider));
                    break;
            }
        }
    }
}
