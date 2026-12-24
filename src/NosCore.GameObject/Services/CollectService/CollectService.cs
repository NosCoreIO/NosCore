//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.KillRewards;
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

public sealed class CollectService(IInventoryService inventoryService, INpcCombatCatalog catalog, IItemGenerationService itemProvider, IClock clock,
    IQuestService questService, IRandomProvider random, IItemDeliveryService itemDelivery, IGameEventDispatcher gameEvents)
    : ICollectService
{
    // Objects whose harvest time is 0 (raid seals and obelisks, which drop nothing) keep the bar they had before.
    private const int FallbackHarvestSeconds = 4;

    public async Task<bool> StartAsync(PlayerComponentBundle character, NpcComponentBundle npc)
    {
        if (npc.NpcMonster is not { CanCollect: true } mapObject || !npc.IsAlive)
        {
            return false;
        }

        if (!await HasRequiredItemAsync(character, mapObject))
        {
            return false;
        }

        await character.StartDelayAsync(new DelayPacket
        {
            Delay = (short)(HarvestSeconds(npc.NpcMonster) * 1000),
            Type = DelayPacketType.InUse,
            Packet = new ClientGuriPacket
            {
                Type = GuriPacketType.CollectItem,
                Argument = (int)npc.VisualId
            }
        }, npc.VisualId, clock.GetCurrentInstant());
        return true;
    }

    private static async Task<bool> HasRequiredItemAsync(PlayerComponentBundle character, NpcMonsterDto mapObject)
    {
        if (mapObject.VNumRequired <= 0 || character.Inventory.CountItem(mapObject.VNumRequired) >= mapObject.AmountRequired)
        {
            return true;
        }

        await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FollowingItemRequired,
            2, mapObject.VNumRequired.ToString(), mapObject.AmountRequired));
        return false;
    }

    // A harvestable object's harvest time in seconds is PETINFO c4 of monster.dat.
    private static int HarvestSeconds(NpcMonsterDto mapObject) =>
        mapObject.PetInfoVal4 > 0 ? mapObject.PetInfoVal4 : FallbackHarvestSeconds;

    public async Task<bool> CompleteAsync(PlayerComponentBundle character, int mapNpcId)
    {
        if (character.MapInstance.GetNpcById(mapNpcId) is not { } npc
            || npc.NpcMonster is not { CanCollect: true } mapObject
            || !npc.IsAlive
            || !character.TryCompleteDelay(DelayPacketType.InUse, npc.VisualId, clock.GetCurrentInstant())
            || !await HasRequiredItemAsync(character, mapObject))
        {
            return false;
        }

        if (RetryAfter(npc, mapObject) is { } wait)
        {
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.DoesNotWorkRetryInSeconds,
                4, (int)Math.Ceiling(wait.TotalSeconds)));
            return false;
        }

        // Every listed item has its own chance, so one harvest can give several of them.
        var drops = catalog.GetDrops(mapObject.NpcMonsterVNum);
        var found = drops.Where(d => d.DropChance <= 0 || random.Next(0, ItemKillLoot.DropChanceScale) < d.DropChance).ToList();
        if (found.Count == 0 && drops.Count > 0)
        {
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AttemptFailed));
            return false;
        }

        var taken = 0;
        foreach (var drop in found)
        {
            if (await questService.CountQuestItemAsync(character, drop.VNum, 1, QuestItemSource.Harvest, mapObject.NpcMonsterVNum)
                || await GiveAsync(character, drop))
            {
                taken++;
            }
        }

        if (taken == 0 && found.Count > 0)
        {
            return false;
        }

        if (mapObject.VNumRequired > 0 && mapObject.AmountRequired > 0)
        {
            await character.SendPacketsAsync(inventoryService.RemoveItemAmountByVNum(character, mapObject.VNumRequired, mapObject.AmountRequired));
        }

        CountHarvest(npc, mapObject);
        return true;
    }

    // monster.dat PETINFO c1 and c2: an object gives that many harvests in that many seconds, shared by everyone,
    // counted from the first one. An object with neither has no limit.
    private Duration? RetryAfter(NpcComponentBundle npc, NpcMonsterDto mapObject)
    {
        var left = npc.HarvestsSince + Duration.FromSeconds(mapObject.PetInfoVal2) - clock.GetCurrentInstant();
        return mapObject.PetInfoVal1 > 0 && npc.Harvests >= mapObject.PetInfoVal1 && left > Duration.Zero ? left : null;
    }

    private void CountHarvest(NpcComponentBundle npc, NpcMonsterDto mapObject)
    {
        var now = clock.GetCurrentInstant();
        if (now - npc.HarvestsSince >= Duration.FromSeconds(mapObject.PetInfoVal2))
        {
            npc.HarvestsSince = now;
            npc.Harvests = 0;
        }

        npc.Harvests++;
    }

    private async Task<bool> GiveAsync(PlayerComponentBundle character, DropDto drop)
    {
        var amount = (short)(drop.Amount > 0 ? drop.Amount : 1);
        var delivery = await itemDelivery.DeliverAsync(character, itemProvider.Create(drop.VNum, amount), ItemOverflow.Refuse,
            character.GenerateSayi(SayColorType.Red, Game18NConstString.ReceivedThisItem, 2, drop.VNum.ToString(), amount));
        if (delivery == DeliveryResult.Refused)
        {
            return false;
        }

        await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ReceivedThisItem,
            2, drop.VNum.ToString(), amount));
        if (delivery == DeliveryResult.Inventory)
        {
            await gameEvents.RaiseAsync(new ItemsReceivedEvent(character, drop.VNum, amount));
        }

        return true;
    }
}
