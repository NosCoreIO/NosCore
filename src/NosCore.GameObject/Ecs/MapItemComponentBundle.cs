using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Attributes;
using NosCore.GameObject.Ecs.Components;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs;

[ComponentBundle(
    typeof(EntityIdentityComponent),
    typeof(PositionComponent),
    typeof(MapItemDataComponent)
)]
public partial struct MapItemComponentBundle
{
    public InPacket GenerateIn() => new()
    {
        VisualType = VisualType.Object,
        VisualId = VisualId,
        VNum = VNum == 0 ? string.Empty : VNum.ToString(),
        PositionX = PositionX,
        PositionY = PositionY,
        InItemSubPacket = new InItemSubPacket
        {
            Amount = Amount,
            IsQuestRelative = ForQuest,
            Owner = ShownOwnerId ?? -1
        }
    };

    public DropPacket GenerateDrop() => new()
    {
        VNum = VNum,
        VisualId = VisualId,
        PositionX = PositionX,
        PositionY = PositionY,
        Amount = Amount,
        IsQuest = ForQuest,
        OwnerId = ShownOwnerId
    };

    private long? ShownOwnerId => PartyLoot ? null : OwnerId;
}
