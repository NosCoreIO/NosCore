//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Ecs.Extensions;

public static class NpcBundleExtensions
{
    public static void Respawn(this NpcComponentBundle npc)
    {
        npc.Hp = npc.MaxHp;
        npc.Mp = npc.MaxMp;
        npc.PositionX = npc.FirstX;
        npc.PositionY = npc.FirstY;
        npc.HitList.Clear();
        // Last: whoever sees it alive must already find it whole and at its spawn point.
        npc.IsAlive = true;
    }

    // Shown dying by its own hand: the death event sends its die and stamps its return.
    public static async Task DieByOwnHandAsync(this NpcComponentBundle npc, IBuffService buffService, IGameEventDispatcher gameEvents)
    {
        if (!npc.IsAlive)
        {
            return;
        }

        npc.Update(static (ref HealthComponent health) =>
        {
            health.Hp = 0;
            health.IsAlive = false;
        });
        await buffService.ClearAsync(npc);
        await gameEvents.RaiseAsync(new EntityDiedEvent(npc, npc, new Dictionary<Arch.Core.Entity, int>()));
    }

    // Returns the HP actually given back, never past the maximum; a dead NPC gets none.
    public static int RestoreHp(this NpcComponentBundle npc, int hp)
    {
        var healed = npc.IsAlive ? Math.Max(Math.Min(npc.MaxHp - npc.Hp, hp), 0) : 0;
        npc.Hp += healed;
        return healed;
    }

    public static async Task TakeDownAsync(this NpcComponentBundle signpost)
    {
        var map = signpost.MapInstance;
        var visualId = signpost.VisualId;
        if (!map.RemoveNpc(signpost))
        {
            return;
        }

        await map.SendPacketsAsync([
            GenerateDie(visualId),
            new OutPacket { VisualType = VisualType.Npc, VisualId = visualId },
        ]);
    }

    // A dead NPC is shown as its own killer, whoever struck the last blow.
    public static DiePacket GenerateDie(this NpcComponentBundle npc) => GenerateDie(npc.VisualId);

    private static DiePacket GenerateDie(long visualId) =>
        new() { VisualType = VisualType.Npc, VisualId = visualId, TargetVisualType = VisualType.Npc, TargetId = visualId };

    // Sent before the respawned NPC's `in`, so no client keeps the dead one selected.
    public static GuriPacket GenerateCancelTarget(this NpcComponentBundle npc) =>
        new() { Type = GuriPacketType.CancelTarget, Argument = (uint)VisualType.Npc, SecondArgument = (uint)npc.VisualId, EntityId = null };

    public static void InitializeShop(this NpcComponentBundle bundle,
        IReadOnlyList<ShopDto> shopDtos, NpcTalkDto? npcTalkDto, List<ShopItemDto> shopItemsDto,
        IItemGenerationService itemProvider, IReadOnlyList<ShopSkill>? shopSkills = null)
    {
        if (shopDtos.Count == 0)
        {
            return;
        }

        var shops = new Dictionary<int, Shop>();
        foreach (var shopDto in shopDtos)
        {
            var shopItemsList = new ConcurrentDictionary<int, ShopItem>();
            foreach (var shopItemDto in shopItemsDto.Where(si => si.ShopId == shopDto.ShopId))
            {
                var shopItem = new ShopItem { ItemInstance = itemProvider.Create(shopItemDto.ItemVNum, -1) };
                GameObjectMapper.CopyTo(shopItemDto, shopItem);
                shopItemsList[shopItemDto.ShopItemId] = shopItem;
            }
            var shop = GameObjectMapper.ToShop(shopDto);
            if (string.IsNullOrEmpty(shopDto.NameI18NKey))
            {
                shop.Name = npcTalkDto?.Name is { HasText: true } title ? title : bundle.NpcMonster?.Name ?? new I18NString();
            }
            shop.OwnerCharacter = null;
            shop.ShopItems = shopItemsList;
            shop.ShopSkills = shopSkills?.Where(s => s.ShopId == shopDto.ShopId).ToList() ?? [];
            shops[shop.ShopId] = shop;
        }
        bundle.Shop = shops.Values.First();
    }

    public static Task AnswerRequestAsync(this NpcComponentBundle npc, ClientSession requester, IShopOpeningService shopOpening)
    {
        var character = requester.Character;
        if (npc.NpcMonster is { } kind && character.Quests.Values.FirstOrDefault(q => q.CompletedOn == null
                && q.ObjectivesCompletedOn == null && q.Quest.InterimNpcVNum == kind.NpcMonsterVNum)?.Quest.InterimDialogId is { } interim)
        {
            return requester.SendPacketAsync(character.GenerateNpcReq(interim));
        }

        if (npc.Dialog is { } dialog and not 0)
        {
            return requester.SendPacketAsync(npc.GenerateNpcReq(dialog));
        }

        if (npc.Shop != null)
        {
            return shopOpening.OpenAsync(requester, new ShoppingPacket
            {
                VisualType = VisualType.Npc,
                VisualId = npc.VisualId,
                ShopType = 0,
                Unknown = 0
            });
        }

        return Task.CompletedTask;
    }
}
