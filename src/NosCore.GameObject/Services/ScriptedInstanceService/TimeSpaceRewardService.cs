//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Instances.Abstractions;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ServerPackets.Event;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public class TimeSpaceRewardService(IScriptedInstanceService scriptedInstanceService,
            IItemGenerationService itemGenerationService, IItemDeliveryService itemDeliveryService, IItemCatalog itemCatalog,
            IRandomProvider random, ISoundFlowerService soundFlowers)
        : ITimeSpaceRewardService
    {
        public async Task<bool> OpenChestAsync(ClientSession session)
        {
            var character = session.Character;
            if (character.MapInstance is not { } map
                || scriptedInstanceService.GetRun(map.MapInstanceId) is not { Host: TimeSpaceRunHost host } run
                || host.Entrance.Definition is not { } definition
                || run.IsVisitedBy(character)
                || !host.KnowsFirstClears
                || !run.TryOpenChest(character.CharacterId))
            {
                return false;
            }

            var drawn = run.IsLoserMode || definition.DrawItems.Count == 0
                ? null
                : definition.DrawItems[random.Next(0, definition.DrawItems.Count)];
            var bonuses = run.IsLoserMode ? [] : definition.GiftItems.Where(g => !IsSoundFlower(g)).ToList();
            var specials = host.IsFirstClearOf(character.CharacterId) ? definition.SpecialItems : [];
            var given = new HashSet<InstanceGift>(ReferenceEqualityComparer.Instance);
            foreach (var gift in bonuses.Concat(specials).Append(drawn).OfType<InstanceGift>())
            {
                var item = itemGenerationService.Create(gift.VNum, gift.Amount, 0, 0, gift.Design);
                // The special item comes with the first clear only; recordings show a full parcel box refusing the others.
                if (specials.Contains(gift) || await itemDeliveryService.HasRoomForAsync(character, [item]))
                {
                    await itemDeliveryService.GiveAsync(character, item);
                    given.Add(gift);
                }
            }

            if (!run.IsLoserMode && definition.GiftItems.Any(IsSoundFlower))
            {
                await soundFlowers.OfferFlowerQuestAsync(character);
            }

            // The chest lists only what was handed out, so an item refused for a full parcel box leaves its slot empty.
            InstanceGift? Given(InstanceGift? gift) => gift != null && given.Contains(gift) ? gift : null;
            await session.SendPacketAsync(new RepayPacket
            {
                BonusRewards = Slots(bonuses.Select(Given), 3),
                SpecialRewards = Slots(specials.Select(Given), 2),
                DrawnReward = Slot(Given(drawn))
            });
            return true;
        }

        // The Sound Flower a stone lists goes to the quest window; the chest never holds it.
        private bool IsSoundFlower(InstanceGift gift) => itemCatalog.GetItem(gift.VNum)?.Effect == ItemEffectType.SoundFlower;

        private static List<RepaySubPacketItem> Slots(IEnumerable<InstanceGift?> gifts, int count) =>
            [.. gifts.Take(count).Select(Slot)];

        private static RepaySubPacketItem Slot(InstanceGift? gift) =>
            gift == null ? new RepaySubPacketItem() : new RepaySubPacketItem { ItemId = gift.VNum, Amount = gift.Amount };
    }
}
