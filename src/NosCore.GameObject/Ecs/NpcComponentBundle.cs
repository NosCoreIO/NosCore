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
    typeof(HarvestComponent),
    typeof(SignpostComponent),
    typeof(HiddenTimeSpaceStoneComponent),
    typeof(WalkAllowanceComponent)
)]
public readonly partial struct NpcComponentBundle : IWalkedEntity
{
    private const short LedGroupEffect = 3;

    public InPacket GenerateIn(short? dialog = null)
    {
        var packet = this.GenerateIn(SpawnEffectType.NoEffect, dialog ?? Dialog ?? 0);
        var leader = this.IsSunWolf() ? this.Summoner()?.VisualId ?? 0 : LeaderId;
        if (leader != 0 && packet.InNonPlayerSubPacket is { } nonPlayer)
        {
            nonPlayer.GroupEffect = LedGroupEffect;
            nonPlayer.Owner = leader;
        }

        if (SignpostOwnerId != 0 && packet.InNonPlayerSubPacket is { } signpost)
        {
            signpost.Title = Game18NConstString.UserMiniland;
            signpost.TitleArguments = new Game18NArguments(1) { SignpostOwnerName ?? string.Empty };
        }

        if (HiddenStoneVNum != 0 && packet.InNonPlayerSubPacket is { } stone)
        {
            stone.Title = Game18NConstString.HiddenTimeSpaceOf;
            stone.TitleArguments = new Game18NArguments(1) { HiddenStoneOwnerName ?? string.Empty };
        }

        return packet;
    }
}
