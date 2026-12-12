//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Mapping;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Map;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Ecs.Extensions
{
    public static class NonPlayableEntityExtension
    {
        public static InPacket GenerateIn(this INonPlayableEntity entity, SpawnEffectType spawnEffect, short dialog = 0)
        {
            return new InPacket
            {
                VisualType = entity.VisualType,
                VisualId = entity.VisualId,
                VNum = entity.VNum == 0 ? string.Empty : entity.VNum.ToString(CultureInfo.InvariantCulture),
                PositionX = entity.PositionX,
                PositionY = entity.PositionY,
                Direction = entity.Direction,
                InNonPlayerSubPacket = new InNonPlayerSubPacket
                {
                    Dialog = dialog,
                    InAliveSubPacket = new InAliveSubPacket
                    {
                        Hp = entity.MaxHp > 0 ? (int)(entity.Hp / (float)entity.MaxHp * 100) : 100,
                        Mp = entity.MaxMp > 0 ? (int)(entity.Mp / (float)entity.MaxMp * 100) : 100
                    },
                    SpawnEffect = spawnEffect,
                    IsSitting = entity.IsSitting,
                }
            };
        }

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
                shop.Name = npcTalkDto?.Name ?? bundle.NpcMonster?.Name ?? new I18NString();
                shop.OwnerCharacter = null;
                shop.ShopItems = shopItemsList;
                shop.ShopSkills = shopSkills?.Where(s => s.ShopId == shopDto.ShopId).ToList() ?? [];
                shops[shop.ShopId] = shop;
            }
            bundle.Shop = shops.Values.First();
        }

        // One AI step, driven by the owning map's life loop. When the AI is absent
        // (or the entity has no aggro target this tick) we fall back to the original
        // random-wander behaviour. Both monsters (targeting players) and NPCs
        // (targeting hostile mobs) flow through the same TickAsync — the AI
        // implementation decides what counts as a target based on the entity's
        // race/hostility.
        public static async Task TickLifeAsync(this INonPlayableEntity entity, IMonsterAi? monsterAi, IHeuristic distanceCalculator, IClock clock, IRandomProvider random)
        {
            var acted = false;
            if (monsterAi != null)
            {
                acted = await monsterAi.TickAsync(entity);
            }

            if (!acted)
            {
                await entity.MoveAsync(distanceCalculator, clock, random);
            }
        }

        public static Task AnswerRequestAsync(this NpcComponentBundle npc, ClientSession requester)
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
                return requester.HandlePacketsAsync(new[]
                {
                    new ShoppingPacket
                    {
                        VisualType = VisualType.Npc,
                        VisualId = npc.VisualId,
                        ShopType = 0,
                        Unknown = 0
                    }
                });
            }

            return Task.CompletedTask;
        }
    }
}
