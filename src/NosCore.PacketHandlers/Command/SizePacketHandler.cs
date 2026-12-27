//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class SizePacketHandler
        : PacketHandler<SizePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SizePacket sizePacket, ClientSession session)
        {
            IAliveEntity? entity;
            switch (sizePacket.VisualType)
            {
                case VisualType.Player:
                    entity = session.Character;
                    break;
                case VisualType.Monster:
                    entity = session.Character.MapInstance.FindMonster(s => s.VisualId == sizePacket.VisualId);
                    break;
                case VisualType.Npc:
                    entity = session.Character.MapInstance.FindNpc(s => s.VisualId == sizePacket.VisualId);
                    break;
                default:
                    return session.ShowHelpAsync(sizePacket);
            }

            if (entity == null)
            {
                return session.CannotFindAsync(sizePacket.VisualId);
            }
            entity.Size = sizePacket.Size;
            return session.Character.MapInstance.SendPacketAsync(entity.GenerateCharSc());
        }
    }
}
