//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.MinilandPointService;
using NodaTime;
using NosCore.Algorithm.ReputationService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MinilandService
{
    public sealed record MinigameTable(ClientSession Session, MinigamePacket Packet, Miniland Miniland,
        MapDesignObject Object, IItemInstance Instance, MinigameType Game)
    {
        public short MinigameVNum => Instance.ItemVNum;
    }

    public interface IMinigameService
    {
        // Checks the packet names a minigame the player may use, then runs what it asks for.
        Task AnswerAsync(ClientSession session, MinigamePacket packet);

        Task PlayAsync(MinigameTable table);

        Task BroadcastEffectAsync(MinigameTable table);

        Task ShowBoxLevelsAsync(MinigameTable table);

        Task SelectGiftAsync(MinigameTable table);

        Task ShowManagementAsync(MinigameTable table);

        Task RefillAsync(MinigameTable table);

        Task ShowGiftsAsync(MinigameTable table);

        Task OpenGiftBatchAsync(MinigameTable table);

        Task UseCouponAsync(MinigameTable table);
    }

    public class MinigameService(IInventoryService inventoryService, IItemGenerationService itemProvider, IMinigameRewardService minigameRewards,
        IClock clock, IItemCatalog itemCatalog, IItemDeliveryService itemDelivery, IHeldEffectService heldEffects,
        IMinilandService minilandProvider, IMinilandPointService minilandPoints,
        IReputationService reputationService, IEquipmentStatsService equipmentStats) : IMinigameService
    {
        public Task AnswerAsync(ClientSession session, MinigamePacket packet)
        {
            var miniland = minilandProvider.GetMiniland(session.Character.CharacterId);
            var minilandObject =
                session.Character.MapInstance.MapDesignObjects.Values.FirstOrDefault(s =>
                    s.Slot == packet.Id);
            if ((minilandObject == null) || (miniland == null))
            {
                return Task.CompletedTask;
            }

            if (minilandObject.InventoryItemInstance?.ItemInstance is not { Item.IsWarehouse: false } instance
                || instance.Item.MinigameType is not { } game)
            {
                return Task.CompletedTask;
            }

            var ownerOnly = packet.Type is MinigamePacketType.ShowManagement or MinigamePacketType.Refill
                or MinigamePacketType.ShowGifts or MinigamePacketType.OpenGiftBatch or MinigamePacketType.UseCoupon;
            if (ownerOnly && minilandObject.InventoryItemInstance.CharacterId != session.Character.CharacterId)
            {
                return Task.CompletedTask;
            }

            var table = new MinigameTable(session, packet, miniland, minilandObject, instance, game);
            return packet.Type switch
            {
                MinigamePacketType.Play => PlayAsync(table),
                MinigamePacketType.BroadcastEffect => BroadcastEffectAsync(table),
                MinigamePacketType.ShowBoxLevels => ShowBoxLevelsAsync(table),
                MinigamePacketType.SelectGift => SelectGiftAsync(table),
                MinigamePacketType.ShowManagement => ShowManagementAsync(table),
                MinigamePacketType.Refill => RefillAsync(table),
                MinigamePacketType.ShowGifts => ShowGiftsAsync(table),
                MinigamePacketType.OpenGiftBatch => OpenGiftBatchAsync(table),
                MinigamePacketType.UseCoupon => UseCouponAsync(table),
                _ => Task.CompletedTask
            };
        }

        private const int GiftSlots = 9;

        private long RewardCost(PlayerComponentBundle player)
        {
            var reduction = 0;
            foreach (var bCard in heldEffects.Of(player))
            {
                switch (bCard.Effect())
                {
                    case BCardEffect.DecreaseProductionPointConsume:
                        reduction += BattleStatsProvider.ScaleByLevel(bCard, player.Level);
                        break;
                    case BCardEffect.IncreaseProductionPointConsume:
                        reduction -= BattleStatsProvider.ScaleByLevel(bCard, player.Level);
                        break;
                }
            }

            return minilandPoints.GetRewardCost(reduction);
        }

        public async Task UseCouponAsync(MinigameTable table)
        {
            var item = table.Session.Character.Inventory.Select(s => s.Value)
                .Where(s => s.ItemInstance?.Item.Effect == ItemEffectType.MinigameDurabilityCoupon).OrderBy(s => s.Slot)
                .FirstOrDefault();
            if (item == null)
            {
                await table.Session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.NoCoupons));
                return;
            }

            var missing = table.Instance.Item.MinilandObjectPoint - table.Instance.DurabilityPoint;
            if (missing < minilandPoints.MinCouponRepair)
            {
                await table.Session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CanNotUseCouponNow));
                return;
            }

            var point = Math.Min(item.ItemInstance.Item.EffectValue, missing);
            await table.Session.Character.UseUpOneAsync(inventoryService, item);
            table.Instance.DurabilityPoint += point;
            await table.Session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.ToppedUpPoints, 4, point));
            await ShowManagementAsync(table);
        }

        public Task ShowManagementAsync(MinigameTable table)
        {
            return table.Session.SendPacketAsync(new MloMgPacket
            {
                MinigameVNum = table.MinigameVNum,
                MinilandPoint = table.Miniland.MinilandPoint,
                Unknown1 = 0,
                Unknown2 = 0,
                DurabilityPoint = table.Instance.DurabilityPoint,
                MinilandObjectPoint = table.Instance.Item.MinilandObjectPoint
            });
        }

        public async Task OpenGiftBatchAsync(MinigameTable table)
        {
            if (Tier(table.Packet) is not { } tier)
            {
                return;
            }

            var amount = table.Object.BoxAmount(tier);
            if (amount == 0)
            {
                return;
            }

            // Room is asked for all a batch can hold, so that a refusal cannot be used to draw again.
            var largest = minigameRewards.GetRewards(table.MinigameVNum, tier).GroupBy(reward => reward.ItemVNum)
                .Select(rewards => itemProvider.Create(rewards.Key, (short)(amount * rewards.Max(reward => reward.Amount)))).ToList();
            if (!await itemDelivery.HasRoomForAsync(table.Session.Character, largest))
            {
                return;
            }

            // Up to 255 boxes, each drawing several of an item: more than a byte counts.
            var gifts = new Dictionary<short, int>();
            for (var i = 0; i < amount; i++)
            {
                var reward = minigameRewards.DrawReward(table.MinigameVNum, tier);
                if (reward == null)
                {
                    return;
                }

                gifts[reward.ItemVNum] = gifts.GetValueOrDefault(reward.ItemVNum) + reward.Amount;
            }

            // A visitor may have earned another box meanwhile.
            table.Object.SetBoxAmount(tier, (byte)(table.Object.BoxAmount(tier) - amount));

            foreach (var (vnum, total) in gifts)
            {
                await itemDelivery.GiveAsync(table.Session.Character, itemProvider.Create(vnum, (short)total));
            }

            // A box can hold more kinds of item than the window has places for.
            await SendGiftsAsync(table, gifts.Take(GiftSlots)
                .Select(gift => new MloPmgSubPacket { BoxVNum = gift.Key, BoxAmount = gift.Value }).ToList());
        }

        public Task ShowGiftsAsync(MinigameTable table) => SendGiftsAsync(table, []);

        private Task SendGiftsAsync(MinigameTable table, IReadOnlyCollection<MloPmgSubPacket> opened)
        {
            return table.Session.SendPacketAsync(new MloPmgPacket
            {
                MinigameVNum = table.MinigameVNum,
                MinilandPoint = table.Miniland.MinilandPoint,
                LowDurability = table.Instance.DurabilityPoint < 1000,
                IsFull = table.Object.HasFullBox,
                MloPmgSubPackets = itemCatalog.GetItemsWithEffect(ItemEffectType.MinigameChest)
                    .OrderBy(chest => chest.EffectValue)
                    .Select(chest => new MloPmgSubPacket { BoxVNum = chest.VNum, BoxAmount = table.Object.BoxAmount(chest.EffectValue) })
                    .Concat(opened)
                    .Concat(Enumerable.Range(0, GiftSlots - opened.Count).Select(_ => new MloPmgSubPacket { BoxVNum = 0, BoxAmount = 0 }))
                    .ToArray()
            });
        }

        public async Task RefillAsync(MinigameTable table)
        {
            var points = (int)((table.Packet.Point ?? 0) / 100);
            if (points <= 0 || table.Instance.DurabilityPoint + points > table.Instance.Item.MinilandObjectPoint)
            {
                return;
            }

            var cost = points * 100;
            if (table.Session.Character.Gold < cost)
            {
                return;
            }

            await table.Session.Character.SpendGoldAsync(cost);
            table.Instance.DurabilityPoint += points;
            await table.Session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.ToppedUpPoints, 4, points));
            await ShowManagementAsync(table);
        }

        public async Task SelectGiftAsync(MinigameTable table)
        {
            var cost = RewardCost(table.Session.Character);
            if (table.Miniland.MinilandPoint < cost)
            {
                await table.Session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughProductionPoints));
                return;
            }

            if (Tier(table.Packet) is not { } tier
                || !table.Session.Character.CanClaimMinigameReward(table.Object.MinilandObjectId, tier))
            {
                return;
            }

            var increase = equipmentStats.Resolve(table.Session.Character).MinigameRewardPercent;
            short Amount(MinigameRewardDto reward) => (short)(reward.Amount * (100 + increase) / 100);

            // As with a batch, each possible reward must fit before one is drawn.
            foreach (var possible in minigameRewards.GetRewards(table.MinigameVNum, tier))
            {
                if (!await itemDelivery.HasRoomForAsync(table.Session.Character, [itemProvider.Create(possible.ItemVNum, Amount(possible))]))
                {
                    return;
                }
            }

            if (minigameRewards.DrawReward(table.MinigameVNum, tier) is not { } reward
                || !table.Session.Character.TryClaimMinigameReward(table.Object.MinilandObjectId, tier))
            {
                return;
            }

            var amount = Amount(reward);
            table.Instance.DurabilityPoint = Math.Max(0, table.Instance.DurabilityPoint - minigameRewards.GetDurabilityCost(table.MinigameVNum, tier));
            await table.Session.SendPacketAsync(new MloRwPacket { Amount = amount, VNum = reward.ItemVNum });
            table.Miniland.MinilandPoint -= cost;
            await table.Session.SendPacketAsync(new MinilandPointPacket { MinilandPoint = table.Miniland.MinilandPoint, Unknown = 100 });
            await itemDelivery.GiveAsync(table.Session.Character, itemProvider.Create(reward.ItemVNum, amount));

            if (table.Miniland.MapInstanceId != table.Session.Character.MapInstanceId)
            {
                table.Object.AddBox(tier);
            }
        }

        public async Task ShowBoxLevelsAsync(MinigameTable table)
        {
            await BroadcastEffectAsync(table);
            var level = table.Session.Character.FinishMinigame(table.Object.MinilandObjectId,
                minigameRewards.GetLevel(table.Game, table.Packet.Point ?? 0), clock.GetCurrentInstant());

            await table.Session.SendPacketAsync(level is { } reached
                ? new MloLvPacket { Level = reached }
                : (IPacket)new MinigamePacket
                { Type = MinigamePacketType.ShowBoxLevels, Id = (byte)table.Game, MinigameVNum = table.MinigameVNum, Unknown = 0, Point = 0 });
        }

        public Task BroadcastEffectAsync(MinigameTable table)
        {
            return table.Session.Character.MapInstance.SendPacketAsync(new GuriPacket
            {
                Type = GuriPacketType.CharacterAnimation,
                Argument = (uint)VisualType.Player,
                EntityId = table.Session.Character.CharacterId,
                Value = 0,
                SecondValue = 0
            });
        }

        private static Task StartAnimationAsync(MinigameTable table)
        {
            return table.Session.Character.MapInstance.SendPacketAsync(new GuriDancePacket
            {
                VisualType = VisualType.Player,
                VisualId = table.Session.Character.CharacterId
            });
        }

        private SayiPacket? Refusal(MinigameTable table)
        {
            var player = table.Session.Character;
            var item = table.Instance.Item;
            if (player.Level < item.LevelMinimum)
            {
                return player.GenerateSayi(SayColorType.Red, Game18NConstString.LevelTooLowForMinigame, 4, item.LevelMinimum);
            }

            if (player.ReputIconValue < item.ReputationMinimum)
            {
                var (minimum, _) = reputationService.GetReputation((ReputationType)item.ReputationMinimum);
                return player.GenerateSayi(SayColorType.Red, Game18NConstString.ReputationTooLowForMinigame, 4, (int)minimum);
            }

            return null;
        }

        public async Task PlayAsync(MinigameTable table)
        {
            if (Refusal(table) is { } refusal)
            {
                await table.Session.SendPacketAsync(refusal);
                return;
            }

            if (table.Instance.DurabilityPoint <= 0)
            {
                await table.Session.SendPacketAsync(table.Session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.NeedToRestoreDurability));
                return;
            }

            // The client's own Start Game sends no point; the confirmation below sends 1.
            if (table.Miniland.MinilandPoint < RewardCost(table.Session.Character) && table.Packet.Point is null)
            {
                await table.Session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = new MinigamePacket
                    {
                        Type = MinigamePacketType.Play,
                        Id = table.Packet.Id,
                        MinigameVNum = table.Packet.MinigameVNum,
                        Point = 1,
                        Unknown = 1
                    },
                    Question = Game18NConstString.NotEnoughProductionPointsAskStart
                });
                return;
            }

            await StartAnimationAsync(table);
            table.Session.Character.StartMinigame(table.Object.MinilandObjectId, clock.GetCurrentInstant());
            await table.Session.SendPacketAsync(new MloStPacket { Game = (short)table.Game });
        }

        private static byte? Tier(MinigamePacket packet) =>
            packet.Point is >= 0 and <= MapDesignObject.HighestBoxTier and { } point ? (byte)point : null;
    }
}
