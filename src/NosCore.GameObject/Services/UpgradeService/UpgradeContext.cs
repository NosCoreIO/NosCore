//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.UpgradeService;

// Bag of validated input + computed costs that the base UpgradeOperation skeleton passes
// between its hooks. Subclasses can stash extra context via ExtraData when needed.
public sealed record UpgradeContext(
    InventoryItemInstance Source,
    InventoryItemInstance? Target,
    long GoldCost,
    IReadOnlyList<MaterialCost> MaterialCosts,
    object? ExtraData = null)
{
    public InventoryItemInstance RequiredTarget =>
        Target ?? throw new InvalidOperationException("This upgrade has no target.");

    public T Data<T>() => ExtraData is T data
        ? data
        : throw new InvalidOperationException($"This upgrade carries no {typeof(T).Name}.");
}

public sealed record MaterialCost(short VNum, short Amount, bool OnSuccessOnly = false)
{
    // Spent even by a failure that spares the other materials.
    public bool IsScroll { get; init; }

    // Kept when the attempt succeeds.
    public bool OnFailureOnly { get; init; }

    // Set when any item of that material will do, such as the event copy of a scroll.
    public MaterialType Material { get; init; }

    // The event copies of a scroll only work on gear bound to the player.
    public bool ForBoundGear { get; init; }

    public static MaterialCost Of(IItemCatalog catalog, MaterialType material, short amount, bool onSuccessOnly = false) =>
        new(catalog.GetMaterialVNum(material), amount, onSuccessOnly) { Material = material };

    public bool IsMetBy(IItemInstance item) =>
        (ForBoundGear || !item.Item.OnlyForBoundItems)
        && (item.ItemVNum == VNum || (Material != MaterialType.None && item.Item.Material == Material));
}
