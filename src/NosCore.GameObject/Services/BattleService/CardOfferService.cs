//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;

namespace NosCore.GameObject.Services.BattleService;

public interface ICardOfferService
{
    // Whether the skill is one that only a card opens, and that card has not.
    bool Refuses(PlayerComponentBundle player, long castId);

    Task OfferAsync(PlayerComponentBundle player, short cardId);

    Task FollowCastAsync(PlayerComponentBundle player, SkillInfo skill);
}

// Type 68 subtype 1 on a card: once a blow has ended it, the skills it names stand beside the character, all of them,
// until the card is cast again. Casting one starts the cooldown of all.
public sealed class CardOfferService(ICardCatalog cards, ISkillCastService skillCastService, IClock clock)
    : ICardOfferService, ISingletonService
{
    private const long CloseOffers = 1;

    public bool Refuses(PlayerComponentBundle player, long castId) =>
        SkillResolver.FindLearned(player, castId)?.Skill is { } skill
        && cards.GetOfferingCard(skill.SkillVNum) is { } card && card != player.OfferingCardId;

    public async Task OfferAsync(PlayerComponentBundle player, short cardId)
    {
        var offered = Offered(player, cardId);
        if (offered.Count == 0)
        {
            return;
        }

        player.OfferingCardId = cardId;
        for (var i = 0; i < offered.Count; i++)
        {
            await player.SendPacketAsync(new MslotPacket { SkillCastId = offered[i].SkillVNum, KeyId = (KeyBind)i });
        }
    }

    public async Task FollowCastAsync(PlayerComponentBundle player, SkillInfo skill)
    {
        if (player.OfferingCardId == 0)
        {
            return;
        }

        if (skill.BCards.Any(b => b.Effect() == BCardEffect.BuffChanceCausing && b.SecondData == player.OfferingCardId))
        {
            player.OfferingCardId = 0;
            await player.SendPacketAsync(new MscPacket { Unknown = CloseOffers });
            return;
        }

        var offered = Offered(player, player.OfferingCardId);
        if (offered.Any(s => s.SkillVNum == skill.SkillVnum))
        {
            await player.StartCooldownsAsync(offered.Where(s => s.SkillVNum != skill.SkillVnum), skillCastService, clock);
        }
    }

    private List<CharacterSkill> Offered(PlayerComponentBundle player, short cardId) =>
        cards.GetCardBCards(cardId).Where(b => b.Effect() == BCardEffect.MeditationSkillCausingChance)
            .Select(b => player.Skills.GetValueOrDefault((short)b.SecondData)).OfType<CharacterSkill>().ToList();
}
