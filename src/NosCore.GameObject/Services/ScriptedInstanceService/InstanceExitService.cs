//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using System;
using System.Threading.Tasks;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RaidService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public sealed class InstanceExitService(IScriptedInstanceService scriptedInstanceService, IRaidTeamService raidTeams,
            ITimeSpaceGiveUpService giveUp, IItemDeliveryService itemDeliveryService,
            IItemGenerationService itemGenerationService)
        : IInstanceExitService, ISingletonService
    {
        public async Task LeaveAsync(ClientSession session)
        {
            var run = scriptedInstanceService.GetRun(session.Character.MapInstance.MapInstanceId);
            if (run == null)
            {
                return;
            }

            if (session.Character.Group.RaidRun == run)
            {
                await raidTeams.LeaveAsync(session);
                return;
            }

            if (run.Host is TimeSpaceRunHost host && run.IsUnderWay && run.EndState == null)
            {
                await GiveUpAsync(session, host, run);
                return;
            }

            await ReturnEntryItemsAsync(session);
            await run.Host.ReturnAsync(session);
        }

        // The waiting time and the dignity come once the player is back outside.
        private async Task GiveUpAsync(ClientSession session, TimeSpaceRunHost host, ScriptedInstanceRun run)
        {
            var (refused, gaveUp) = (false, false);
            await run.RunHostAsync(async () =>
            {
                if (!await giveUp.TakeSeedsAsync(session))
                {
                    refused = true;
                    return;
                }

                gaveUp = true;
                host.GiveUp(run, session.Character);
            });
            if (refused)
            {
                return;
            }

            await host.ReturnAsync(session);
            if (gaveUp)
            {
                await giveUp.PenalizeAsync(session);
            }
        }

        // The client's exit question promises the entry items back to whoever leaves at the starting point.
        public async Task ReturnEntryItemsAsync(ClientSession session)
        {
            if (session.Character.MapInstance is not { } room
                || scriptedInstanceService.GetRun(room.MapInstanceId) is not
                {
                    Host: TimeSpaceRunHost { Entrance.Definition: { } definition }, IsUnderWay: false, EndState: null
                })
            {
                return;
            }

            foreach (var item in definition.RequiredItems)
            {
                await itemDeliveryService.GiveAsync(session.Character, itemGenerationService.Create(item.VNum, item.Amount));
            }
        }
    }
}
