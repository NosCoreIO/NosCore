using System;
using NodaTime;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Ecs.Components;

// A party sharing its loot as a group shows its drops as nobody's, though only the party may take them in the owner window.
public record struct MapItemDataComponent(short VNum, short Amount, long? OwnerId, Instant DroppedAt, Guid ItemInstanceId, IItemInstance? ItemInstance,
    bool PartyLoot, bool ForQuest);
