//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Bazaar
{
    public class CSkillPacketHandler(IClock clock, INpcDialogService npcDialogService) : PacketHandler<CSkillPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(CSkillPacket packet, ClientSession clientSession)
        {
            if (clientSession.Character.BazaarMedal != null)
            {
                await clientSession.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AttackWhileBazar));

                npcDialogService.OpenRemotely(clientSession.Character, NpcDialogWindow.Bazaar);
                await clientSession.SendPacketAsync(clientSession.Character.GenerateBazaarWindow(clock));
                if (clientSession.Character.IsSitting)
                {
                    await clientSession.Character.StandUpAsync();
                }
            }
            else
            {
                await clientSession.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NosMerchantMedaleAllowPlayerToUseNosbazarOnAllGeneralMaps));
            }
        }
    }
}
