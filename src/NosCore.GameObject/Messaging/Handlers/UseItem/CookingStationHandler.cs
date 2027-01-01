//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.Networking;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Messaging.Handlers.UseItem;

[UsedImplicitly]
[OnItemEffect(ItemEffectType.CookingStation)]
public sealed class CookingStationHandler(IInventoryService inventoryService, INpcMonsterCatalog npcMonsters,
    IProductionService production, IClock clock)
{
    [UsedImplicitly]
    public async Task Handle(ItemUsedEvent evt)
    {
        var item = evt.InventoryItem.ItemInstance.Item;
        if (item.ItemType != ItemType.Special
            || npcMonsters.GetNpcMonster(item.EffectValue) is not { MaxHp: > 0, CookingDialog: { } dialog } station
            || !production.HasDishes(station.NpcMonsterVNum))
        {
            return;
        }

        var character = evt.ClientSession.Character;
        await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
        var map = character.MapInstance;
        var npc = map.PlaceNpc(station, character.PositionX, character.PositionY);
        npc.Dialog = dialog;
        npc.Direction = 2;
        npc.Effect = station.EffectIdConstantly;
        npc.EffectDelay = MonsterBundleExtensions.AuraDelayMilliseconds;
        npc.World.AddComponent(npc.Entity, new ExpiryComponent(clock.GetCurrentInstant() + ExpiryComponent.TimePerHp * npc.MaxHp));
        await map.SendPacketAsync(npc.GenerateIn());
    }
}
