//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;

namespace NosCore.GameObject.Services.BattleService;

public interface IMeditationService
{
    Task FollowCastAsync(PlayerComponentBundle player, SkillInfo skill);
}

// Meditation ends the spirit its caster holds and offers one skill for each spirit it can end, beside the
// character. Casting one of them starts the cooldown of all.
public sealed class MeditationService(INpcCombatCatalog catalog, ISkillCastService skillCastService, IClock clock)
    : IMeditationService, ISingletonService
{
    private const long StartCooldownMark = -10;

    public async Task FollowCastAsync(PlayerComponentBundle player, SkillInfo skill)
    {
        if (player.Skills.Values.FirstOrDefault(s => s.Skill?.Trigger == SkillTrigger.Meditation) is not { } meditation)
        {
            return;
        }

        var spirits = Spirits(player, meditation.SkillVNum);
        if (skill.SkillVnum == meditation.SkillVNum)
        {
            for (var i = 0; i < spirits.Count; i++)
            {
                await player.SendPacketAsync(new MslotPacket { SkillCastId = spirits[i].SkillVNum, KeyId = (KeyBind)i });
            }

            return;
        }

        if (spirits.All(s => s.SkillVNum != skill.SkillVnum))
        {
            return;
        }

        foreach (var other in spirits.Where(s => s.SkillVNum != skill.SkillVnum))
        {
            await StartCooldownAsync(player, other);
        }
    }

    private List<CharacterSkill> Spirits(PlayerComponentBundle player, short meditation)
    {
        var ended = catalog.GetSkillBCards(meditation).Where(b => b.Effect() == BCardEffect.BuffChanceRemoving)
            .Select(b => b.SecondData).ToHashSet();
        return player.Skills.Values
            .Where(s => s.Skill != null && catalog.GetSkillBCards(s.SkillVNum)
                .Any(b => b.Effect() == BCardEffect.BuffChanceCausing && ended.Contains(b.SecondData)))
            .OrderBy(s => s.Skill.CastId)
            .ToList();
    }

    private async Task StartCooldownAsync(PlayerComponentBundle player, CharacterSkill skill)
    {
        var now = clock.GetCurrentInstant();
        var cooldown = skillCastService.Cooldown(player, skill.Skill.Cooldown, skill.Skill.Type, skill.Skill.CastId);
        skill.LastUse = now;
        skill.CommittedCooldown = cooldown;
        player.PendingResets[skill.Skill.CastId] = now.Plus(cooldown);
        await player.SendPacketAsync(new SkillResetPacket
        {
            CastId = StartCooldownMark,
            Unknown1 = skill.Skill.CastId,
            Unknown2 = (short)(cooldown.TotalMilliseconds / 100),
        });
    }
}
