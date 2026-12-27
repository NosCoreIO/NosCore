//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Battle;

namespace NosCore.GameObject.Services.BattleService;

public static class SharedCooldown
{
    private const long StartCooldownMark = -10;

    // Skills that go on cooldown because another of their set was cast.
    public static async Task StartCooldownsAsync(this PlayerComponentBundle player, IEnumerable<CharacterSkill> skills,
        ISkillCastService skillCastService, IClock clock)
    {
        foreach (var skill in skills)
        {
            var now = clock.GetCurrentInstant();
            var cooldown = skillCastService.Cooldown(player, skill.Skill.SkillVNum, skill.Skill.Cooldown, skill.Skill.Type, skill.Skill.CastId);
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
}
