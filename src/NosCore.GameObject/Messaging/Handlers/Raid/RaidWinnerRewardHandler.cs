//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.RaidService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Messaging.Handlers.Raid
{
    // A winner gets the raid's reputation, then its raid box, and a second box when an extra box chance rolls.
    // A winner above the raid's level range gets neither box.
    [UsedImplicitly]
    public sealed class RaidWinnerRewardHandler(IPenaltyService penaltyService, IBuffService buffService,
        IPassiveSkillService passiveSkillService, IEquipmentStatsService equipmentStatsService, IRandomProvider random,
        IItemDeliveryService itemDelivery, IItemGenerationService itemProvider, ILogger<RaidWinnerRewardHandler> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage)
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

            if (character.Level > raid.EffectiveLevelMaximum)
            {
                return;
            }

            await GiveRaidBoxAsync(character, raid);

            var extraBoxChance = buffService.GetActiveBuffs(character).SelectMany(b => b.BCards)
                .Concat(passiveSkillService.GetBCards(character))
                .Concat(equipmentStatsService.Resolve(character).BCards ?? [])
                .Where(b => b.Effect() == BCardEffect.ExtraRaidBoxChance)
                .Sum(b => b.FirstData);
            if (random.RollsPercent(extraBoxChance))
            {
                await GiveRaidBoxAsync(character, raid);
            }

            foreach (var special in raid.Definition?.SpecialItems ?? [])
            {
                await DeliverAsync(character, raid, special,
                    character.GenerateSayi(SayColorType.Yellow, Game18NConstString.ReceivedItem, 2, special.VNum));
            }
        }

        private async Task GiveRaidBoxAsync(PlayerComponentBundle character, ScriptedInstance raid)
        {
            foreach (var gift in raid.Definition?.GiftItems ?? [])
            {
                await DeliverAsync(character, raid, gift, character.GenerateSayi(SayColorType.Red, Game18NConstString.RaidBoxReceived));
            }
        }

        private async Task DeliverAsync(PlayerComponentBundle character, ScriptedInstance raid, InstanceGift gift, SayiPacket line)
        {
            if (await itemDelivery.DeliverAsync(character, itemProvider.Create(gift.VNum, gift.Amount, random.Roll(gift), 0, gift.Design),
                    ItemOverflow.Refuse, line) != DeliveryResult.Inventory)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.RAID_REWARD_NO_ROOM],
                    raid.ScriptedInstanceId, gift.VNum, character.CharacterId);
            }
        }
    }
}
