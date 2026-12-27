//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Instances.Abstractions;

namespace NosCore.GameObject.Services.RainbowBattleService
{
    public interface IRainbowBattleRunHostProvider
    {
        RainbowBattleRunHost For(ScriptedInstanceDefinition definition);
    }

    public sealed class RainbowBattleRunHostProvider(ISessionRegistry sessionRegistry, IMapChangeService mapChangeService,
        IItemDeliveryService itemDelivery, IItemGenerationService itemGenerationService, IPenaltyService penaltyService,
        IRandomProvider random, IClock clock, Wolverine.IMessageBus messageBus) : IRainbowBattleRunHostProvider, ISingletonService
    {
        public RainbowBattleRunHost For(ScriptedInstanceDefinition definition) =>
            new(definition, sessionRegistry, mapChangeService, itemDelivery, itemGenerationService, penaltyService, random, clock,
                messageBus);
    }
}
