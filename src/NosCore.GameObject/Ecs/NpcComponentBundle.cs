using NosCore.GameObject.Ecs.Attributes;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets;
using NosCore.Packets.Enumerations;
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
    typeof(RecipesComponent),
    typeof(BuffStateComponent),
    typeof(AggroComponent),
    typeof(ChasePathComponent),
    typeof(SkillCooldownComponent),
    typeof(HitListComponent),
    typeof(RespawnComponent),
    typeof(EscortComponent),
    typeof(ScriptedNpcComponent),
    typeof(SignpostComponent)
)]
public readonly partial struct NpcComponentBundle : INonPlayableEntity
{
    public Arch.Core.Entity Handle => Entity;
    public short MapX => FirstX;
    public short MapY => FirstY;

    private const short LedGroupEffect = 3;

    public InPacket GenerateIn(short? dialog = null)
    {
        var packet = this.GenerateIn(SpawnEffectType.NoEffect, dialog ?? Dialog ?? 0);
        if (LeaderId != 0 && packet.InNonPlayerSubPacket is { } nonPlayer)
        {
            nonPlayer.GroupEffect = LedGroupEffect;
            nonPlayer.Owner = LeaderId;
        }

        if (SignpostOwnerId != 0 && packet.InNonPlayerSubPacket is { } signpost)
        {
            signpost.Title = Game18NConstString.UserMiniland;
            signpost.TitleArguments = new Game18NArguments(1) { SignpostOwnerName ?? string.Empty };
        }

        return packet;
    }
}
