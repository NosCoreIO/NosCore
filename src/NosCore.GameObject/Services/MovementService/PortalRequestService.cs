//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.Act4RaidService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RaidService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MovementService
{
    public class PortalRequestService(IMovementService movementService, IRaidGateService raidGate,
        IAct4RaidService act4RaidService, IScriptedInstanceService scriptedInstanceService) : IPortalRequestService
    {
        public async Task UseAsync(ClientSession session, bool confirmed = false)
        {
            if (movementService.FindPortal(session) is (PortalResult.Ready, { } wayOut)
                && await scriptedInstanceService.AskToStartAsync(session, wayOut))
            {
                return;
            }

            var result = await movementService.UsePortalAsync(session);
            if (result == PortalResult.NoPortal)
            {
                if (await scriptedInstanceService.UseExitAsync(session) || await scriptedInstanceService.UseTeamPortalAsync(session))
                {
                    return;
                }

                if (!await act4RaidService.UseGateAsync(session, confirmed) && !await raidGate.UseGateAsync(session))
                {
                    // Nothing stands here: the portal closed, or the player was held back on the way to it.
                    RequestInProgress.Settle();
                }

                return;
            }

            if (result == PortalResult.EnemyCitadel)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CannotMoveToEnemyCitadel));
                return;
            }

            if (result == PortalResult.Locked)
            {
                await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Default, Game18NConstString.GateLocked));
                return;
            }

            if (result != PortalResult.TooSoon)
            {
                return;
            }

            await session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.WillMoveShortly));
        }
    }
}
