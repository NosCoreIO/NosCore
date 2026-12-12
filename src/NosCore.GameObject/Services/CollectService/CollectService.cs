//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Networking;
using NosCore.Shared.Enumerations;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;

namespace NosCore.GameObject.Services.CollectService;

public sealed class CollectService(INpcCombatCatalog catalog, IItemGenerationService itemProvider, IClock clock,
    IGameEventDispatcher gameEvents, IQuestService questService, IRandomProvider random) : ICollectService
{
    public const int CollectDelay = 4000;

    public async Task<bool> StartAsync(PlayerComponentBundle character, NpcComponentBundle npc)
    {
        if (npc.NpcMonster is not { CanCollect: true } || !npc.IsAlive)
        {
            return false;
        }

        await character.StartDelayAsync(new DelayPacket
        {
            Delay = CollectDelay,
            Type = DelayPacketType.InUse,
            Packet = new ClientGuriPacket
            {
                Type = GuriPacketType.CollectItem,
                Argument = (int)npc.VisualId
            }
        }, npc.VisualId, clock.GetCurrentInstant());
        return true;
    }

    public async Task<bool> CompleteAsync(PlayerComponentBundle character, int mapNpcId)
    {
        if (character.MapInstance.GetNpcById(mapNpcId) is not { } npc
            || npc.NpcMonster is not { CanCollect: true } mapObject
            || !npc.IsAlive
            || !character.TryCompleteDelay(DelayPacketType.InUse, npc.VisualId, clock.GetCurrentInstant()))
        {
            return false;
        }

        var drop = catalog.GetDrops(mapObject.NpcMonsterVNum).FirstOrDefault();
        if (drop is { DropChance: > 0 } && random.Next(0, RewardService.DropChanceScale) >= drop.DropChance)
        {
            await character.SendPacketAsync(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.AttemptFailed });
            return false;
        }

        var forQuest = drop != null && questService.TakesQuestItem(character, drop.VNum, QuestItemSource.Harvest, mapObject.NpcMonsterVNum);
        if (drop != null && !forQuest)
        {
            var amount = (short)(drop.Amount > 0 ? drop.Amount : 1);
            var item = itemProvider.Create(drop.VNum, amount);
            var added = character.InventoryService.AddItemToPocket(
                InventoryItemInstance.Create(item, character.CharacterId));
            if (added is not { Count: > 0 })
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughSpace));
                return false;
            }

            await character.SendPacketAsync(added.GeneratePocketChange());
            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Red, Game18NConstString.ReceivedThisItem,
                2, drop.VNum.ToString(), amount));
            await character.SendPacketAsync(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.ReceivedThisItem,
                ArgumentType = 2,
                Game18NArguments = { drop.VNum.ToString(), amount },
            });
        }

        // The object stays on the map, so it can be harvested again straight away.
        await gameEvents.RaiseAsync(new MapEntityCollectedEvent(character, npc));
        return true;
    }
}
