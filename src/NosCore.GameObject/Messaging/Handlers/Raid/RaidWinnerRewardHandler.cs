//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.RaidService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;

namespace NosCore.GameObject.Messaging.Handlers.Raid
{
    // A winner gets the raid's reputation, then its raid box, and a second box when an extra box chance rolls.
    // A helper gets neither box. What the bag cannot hold is sent as a parcel.
    [UsedImplicitly]
    public sealed class RaidWinnerRewardHandler(IPenaltyService penaltyService, IHeldEffectService heldEffects,
        IRandomProvider random, IItemDeliveryService itemDelivery, IItemGenerationService itemProvider)
    {
        [UsedImplicitly]
        public async Task Handle(RaidMemberWonEvent evt)
        {
            var character = evt.Character;
            var raid = evt.Raid;
            if (raid.Definition is { Reputation: > 0 } paying)
            {
                await character.GainReputationAsync(penaltyService, paying.Reputation);
            }

            if (evt.IsHelper)
            {
                return;
            }

            await GiveRaidBoxAsync(character, raid);

            var extraBoxChance = heldEffects.Of(character)
                .Where(b => b.Effect() == BCardEffect.ExtraRaidBoxChance)
                .Sum(b => b.FirstData);
            if (random.RollsPercent(extraBoxChance))
            {
                await GiveRaidBoxAsync(character, raid);
            }

            foreach (var special in raid.Definition?.SpecialItems ?? [])
            {
                await GiveAsync(character, special,
                    character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ReceivedItem, 2, special.VNum));
            }
        }

        private async Task GiveRaidBoxAsync(PlayerComponentBundle character, ScriptedInstance raid)
        {
            foreach (var gift in raid.Definition?.GiftItems ?? [])
            {
                await GiveAsync(character, gift, character.GenerateSayi(SayColorType.Red, Game18NConstString.RaidBoxReceived));
            }
        }

        private Task GiveAsync(PlayerComponentBundle character, InstanceGift gift, SayiPacket line) =>
            itemDelivery.GiveAsync(character, itemProvider.Create(gift.VNum, gift.Amount, random.Roll(gift), 0, gift.Design), line);
    }
}
