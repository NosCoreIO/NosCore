//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.ArenaService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MovementService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Shared.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.Core.Observability;

namespace NosCore.GameObject.Services.BattleService;

// What a landed blow shows: the struck entity's bars, the su and the portrait of whoever has it selected.
public static class HitPackets
{
    // The target's own HP/MP bars read off `stat`, which goes to the target alone before the su
    // goes to the map, so the bar settles before the damage animates.
    public static Task SendTargetStatAsync(IAliveEntity target, ISessionRegistry sessionRegistry)
    {
        switch (target)
        {
            case PlayerComponentBundle player:
                return player.SendPacketAsync(player.GenerateStat());
            case MateComponentBundle mate when mate.Owner(sessionRegistry) is { } owner:
                return owner.SendPacketAsync(mate.Mate.GeneratePst());
            default:
                return Task.CompletedTask;
        }
    }

    // StPacket broadcast — the selected-target portrait at the top of every
    // client's screen reads off `st`. SuPacket's HpPercentage animates the damage
    // floater but doesn't reliably update the target portrait for monsters (the
    // bar stays at 100/100 until the player re-selects). Broadcasting `st` after
    // the hit keeps every spectator who has this target selected in sync.
    public static Task BroadcastTargetInfoAsync(IAliveEntity target)
    {
        if (target.MapInstance == null) return Task.CompletedTask;
        return target.MapInstance.SendPacketAsync(target.GenerateStatInfo());
    }

    public static Task BroadcastHitAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, HitOutcome outcome,
        HitPresentation presentation)
    {
        if (target.MapInstance == null)
        {
            return Task.CompletedTask;
        }

        var packet = new SuPacket
        {
            VisualType = origin.VisualType,
            VisualId = origin.VisualId,
            TargetVisualType = target.VisualType,
            TargetId = target.VisualId,
            SkillVnum = skill.SkillVnum,
            SkillCooldown = skill.Cooldown,
            AttackAnimation = skill.AttackAnimation,
            SkillEffect = skill.Effect,
            PositionX = presentation.X,
            PositionY = presentation.Y,
            TargetIsAlive = target.IsAlive || outcome.FellEarly,
            HpPercentage = BarPercentages.StruckHp(target.Hp, target.MaxHp, target.IsAlive || outcome.FellEarly),
            Damage = (uint)outcome.Damage,
            HitMode = Drawn(origin, skill, outcome.HitMode, presentation.InArea),
            TargetCurrentHp = target.Hp,
            TargetMaxHp = target.MaxHp,
        };
        return target.MapInstance.SendPacketAsync(packet);
    }

    // Everyone but the main target is drawn as caught in the area rather than as struck by the caster.
    private static SuPacketHitMode Drawn(IAliveEntity origin, SkillInfo skill, SuPacketHitMode hitMode, bool inArea) => hitMode switch
    {
        SuPacketHitMode.Miss => Missed(origin, skill, inArea),
        SuPacketHitMode.SuccessAttack or SuPacketHitMode.NoDamageSuccess when inArea => SuPacketHitMode.AttackedInAoe,
        SuPacketHitMode.CriticalAttack when inArea => SuPacketHitMode.AttackedInAoeCrit,
        _ => hitMode,
    };

    // The packet names do not fit here: 4 is a missed shot, in an area or not, and 7 a melee blow that misses in one.
    private static SuPacketHitMode Missed(IAliveEntity origin, SkillInfo skill, bool inArea)
    {
        var attackerClass = origin is PlayerComponentBundle player ? player.Class : CharacterClassType.Adventurer;
        if (DamageCalculator.KindOf(skill, attackerClass) == AttackKind.Ranged)
        {
            return SuPacketHitMode.RangedMiss;
        }

        return inArea ? SuPacketHitMode.MeleeMissAoe : SuPacketHitMode.Miss;
    }
}
