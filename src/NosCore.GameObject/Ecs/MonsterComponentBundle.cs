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
    typeof(FactionComponent)
)]
public readonly partial struct MonsterComponentBundle : INonPlayableEntity
{
    public Arch.Core.Entity Handle => Entity;
    public short MapX => FirstX;
    public short MapY => FirstY;

    public InPacket GenerateIn()
    {
        var packet = this.GenerateIn(SpawnEffectType.Summon, Dialog ?? 0);
        if (IsTarget && packet.InNonPlayerSubPacket is { } nonPlayer)
        {
            nonPlayer.IsRaidTarget = true;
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
