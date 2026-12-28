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
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;

namespace NosCore.GameObject.Services.BattleService;

public interface IFollowUpSkillService
{
    // Called before a player's cast. A follow-up skill can only be cast while a cast has made it usable;
    // any other skill but the basic attack takes the chance back.
    Task<bool> RefusesAsync(PlayerComponentBundle player, long castId);

    // Type 68 subtype 1 on the skill just cast: by its chance, the skill it names becomes usable for a while.
    // A third value on the skill that opens the chain is the number of follow-ups the whole chain has.
    Task OfferAsync(PlayerComponentBundle player, SkillInfo skill);
}

// A skill whose BCard 68/1 names a follow-up offers it after the cast's hits: the follow-up takes the
// skill's quicklist slot. Casting it, or any other skill but the basic attack, takes the offer back and
// restores the quicklist; so does doing nothing for about five seconds. Casting the follow-up without
// the offer is refused.
public sealed class FollowUpSkillService(INpcCombatCatalog catalog, IRandomProvider random, IClock clock)
    : IFollowUpSkillService, ISingletonService
{
    private static readonly Duration Window = Duration.FromSeconds(5);

    private const short BasicAttackCastId = 0;

    public async Task<bool> RefusesAsync(PlayerComponentBundle player, long castId)
    {
        if (castId == BasicAttackCastId || SkillResolver.FindLearned(player, castId)?.Skill is not { } skill)
        {
            return false;
        }

        if (IsOffered(player, skill.SkillVNum))
        {
            await WithdrawAsync(player);
            return false;
        }

        if (IsFollowUp(player, skill.SkillVNum))
        {
            return true;
        }

        await WithdrawAsync(player);
        return false;
    }

    public async Task OfferAsync(PlayerComponentBundle player, SkillInfo skill)
    {
        foreach (var card in skill.BCards.Where(b => b.Effect() == BCardEffect.MeditationSkillCausingChance))
        {
            if (card.FirstData <= 0 || random.Next(0, 100) >= card.FirstData
                || player.Skills.Values.FirstOrDefault(s => s.Skill?.SkillVNum == card.SecondData)?.Skill is not { } followUp)
            {
                continue;
            }

            int? left = IsFollowUp(player, skill.SkillVnum) ? player.FollowUpsLeft : card.ThirdData > 0 ? card.ThirdData : null;
            if (left == 0)
            {
                return;
            }

            player.FollowUpsLeft = left - 1;
            player.FollowUpSkillVnum = followUp.SkillVNum;
            player.FollowUpExpiresAt = clock.GetCurrentInstant().Plus(Window);
            await player.SendPacketAsync(new MslotPacket { SkillCastId = followUp.SkillVNum, KeyId = KeyBind.SameKey });
            await player.SendPacketsAsync(player.ShowSkillIconsAs(KeyCastId(player, skill), followUp.CastId));
            return;
        }
    }

    // A follow-up has no key of its own: the one it offers shows on the key of the skill that opened the chain,
    // found by walking back over the skills that offer each other. Two follow-ups can name each other.
    private short KeyCastId(PlayerComponentBundle player, SkillInfo skill)
    {
        var walked = new HashSet<short> { skill.SkillVnum };
        var left = new Queue<(short VNum, short CastId)>([(skill.SkillVnum, (short)skill.CastId)]);
        while (left.TryDequeue(out var current))
        {
            var earlier = Offering(player, current.VNum).ToList();
            if (earlier.Count == 0)
            {
                return current.CastId;
            }

            foreach (var offering in earlier.Where(s => walked.Add(s.SkillVNum)))
            {
                left.Enqueue((offering.SkillVNum, offering.CastId));
            }
        }

        return (short)skill.CastId;
    }

    private static async Task WithdrawAsync(PlayerComponentBundle player)
    {
        if (player.FollowUpSkillVnum == 0)
        {
            return;
        }

        player.FollowUpSkillVnum = 0;
        await player.SendFollowUpWithdrawnAsync();
    }

    private bool IsOffered(PlayerComponentBundle player, short skillVnum) =>
        player.FollowUpSkillVnum == skillVnum && player.FollowUpExpiresAt > clock.GetCurrentInstant();

    // A skill another of the player's skills names as its follow-up is only cast through that one.
    private bool IsFollowUp(PlayerComponentBundle player, short skillVnum) => Offering(player, skillVnum).Any();

    private IEnumerable<SkillDto> Offering(PlayerComponentBundle player, short skillVnum) =>
        player.Skills.Values.Select(s => s.Skill).OfType<SkillDto>().Where(s => catalog.GetSkillBCards(s.SkillVNum)
            .Any(b => b.Effect() == BCardEffect.MeditationSkillCausingChance && b.SecondData == skillVnum));
}
