using NosCore.GameObject.Ecs.Attributes;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs;

[ComponentBundle(
    typeof(EntityIdentityComponent),
    typeof(HealthComponent),
    typeof(ManaComponent),
    typeof(PositionComponent),
    typeof(VisualComponent),
    typeof(NpcDataComponent),
    typeof(SpawnComponent),
    typeof(EffectComponent),
    typeof(TimingComponent),
    typeof(NpcStateComponent),
    typeof(NpcShopComponent),
    typeof(BuffStateComponent),
    typeof(AggroComponent),
    typeof(ChasePathComponent),
    typeof(SkillCooldownComponent),
    typeof(SkillResetComponent),
    typeof(MateStateComponent),
    typeof(FactionComponent),
    typeof(HitListComponent),
    typeof(EntityLocationComponent),
    typeof(WalkAllowanceComponent)
)]
public readonly partial struct MateComponentBundle : IWalkedEntity
{
}
