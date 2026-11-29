//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infastructure;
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
    Task OfferAsync(PlayerComponentBundle player, SkillInfo skill);
}

// An official EU trace (2026-11-29) of Volcanic Roar (1085, whose 68/1 names Aftershocks 1932 at
// 100 %) shows the exchange: after the cast's hits the server sends `mslot 1932 -1` and turns the
// quicklist icon of Volcanic Roar into Aftershocks (`qset 1 1 1.1.12.0`). Casting Aftershocks, or
// any other skill but the basic attack, first gets `ms_c 0` and the quicklist back; so does doing
// nothing for about five seconds. Casting Aftershocks without the chance is refused (`cancel 0 12 -1`).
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

            player.FollowUpSkillVnum = followUp.SkillVNum;
            player.FollowUpExpiresAt = clock.GetCurrentInstant().Plus(Window);
            await player.SendPacketAsync(new MslotPacket { SkillCastId = followUp.SkillVNum, KeyId = KeyBind.SameKey });
            await player.SendPacketsAsync(player.ShowSkillIconsAs((short)skill.CastId, followUp.CastId));
            return;
        }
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
    private bool IsFollowUp(PlayerComponentBundle player, short skillVnum) =>
        player.Skills.Values.Any(s => s.Skill != null && catalog.GetSkillBCards(s.Skill.SkillVNum)
            .Any(b => b.Effect() == BCardEffect.MeditationSkillCausingChance && b.SecondData == skillVnum));
}
