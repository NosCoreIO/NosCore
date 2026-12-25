//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging;
using System;
using System.Threading.Tasks;
using NosCore.Algorithm.DignityService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RaidService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public sealed class InstanceExitService(IScriptedInstanceService scriptedInstanceService, IRaidTeamService raidTeams,
            IDignityService dignityService, IEquipmentStatsService equipmentStatsService,
            IItemDeliveryService itemDeliveryService, IItemGenerationService itemGenerationService,
            IGameEventDispatcher gameEvents)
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
                var gaveUp = false;
                await run.RunHostAsync(() =>
                {
                    gaveUp = true;
                    host.LoseLife(run);
                    return Task.CompletedTask;
                });
                // A give-up that used the last life fails the run, which charges the dignity itself.
                if (gaveUp && run.EndState == null)
                {
                    await session.Character.LoseDignityAsync(dignityService, gameEvents, session.Character.DignityPenalty(dignityService, equipmentStatsService));
                }
            }

            await ReturnEntryItemsAsync(session);
            await run.Host.ReturnAsync(session);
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
                await itemDeliveryService.DeliverAsync(session.Character, itemGenerationService.Create(item.VNum, item.Amount), ItemOverflow.AlwaysParcel);
            }
        }
    }
}
