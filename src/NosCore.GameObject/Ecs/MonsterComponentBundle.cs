using NosCore.GameObject.Ecs.Attributes;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Visibility;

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
    typeof(HitListComponent),
    typeof(RespawnComponent),
    typeof(ScriptedMonsterComponent),
    typeof(ObjectiveMarkComponent),
    typeof(FactionComponent),
    typeof(ModeCallsComponent)
)]
public readonly partial struct MonsterComponentBundle : INonPlayableEntity
{
    // Spawning plays the summon animation; a monster already standing there is shown without it.
    public InPacket GenerateIn(SpawnEffectType spawnEffect = SpawnEffectType.Summon)
    {
        var packet = this.GenerateIn(spawnEffect, Dialog ?? 0);
        if (packet.InNonPlayerSubPacket is { } nonPlayer)
        {
            nonPlayer.IsRaidTarget = IsTarget;
            // The field a pet shows its stars in. Packet traces show 1 there for every kind of monster that can be
            // caught, each of which starts as a pet of one star, and 0 for the kinds that cannot.
            nonPlayer.Unknow7 = NpcMonster.CanCatch ? NpcMonster.BaseStarRating : (byte)0;
            if (Morph != 0)
            {
                nonPlayer.Morph = Morph;
            }
        }

        return packet;
    }

    public RbossPacket GenerateRboss() => new()
    {
        VisualType = NosCore.Shared.Enumerations.VisualType.Monster,
        VisualId = VisualId,
        CurrentHp = IsAlive ? Hp : 0,
        MaxHp = MaxHp,
        VNum = VNum
    };
}
