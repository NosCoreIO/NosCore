//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService;

// Where a quest item comes from when it goes straight into a quest's counter instead of the bag.
public enum QuestItemSource
{
    // Picked up from the ground: a collect quest's drop, in the open (type 17 or 3) or in a time-space (type 13), or from
    // monsters of the player's level (type 2).
    Pickup,

    // Harvested from a map object (type 20).
    Harvest,

    // Made at a production NPC (type 8).
    Production,
}

public static class QuestItemSources
{
    public static bool Feeds(this QuestItemSource source, QuestType type) => source switch
    {
        QuestItemSource.Pickup => type is QuestType.Collect or QuestType.CollectInRaid or QuestType.CollectInTs or QuestType.SpecialCollect,
        QuestItemSource.Harvest => type == QuestType.CollectMapEntity,
        QuestItemSource.Production => type == QuestType.Product,
        _ => false,
    };

    // The chat line each kind of quest prints for the item, as "<item> n/m".
    public static Game18NConstString ProgressMessage(QuestType type) => type switch
    {
        QuestType.CollectInTs => Game18NConstString.CollectedFromTimeSpace,
        QuestType.Product => Game18NConstString.Produced,
        _ => Game18NConstString.Collected,
    };
}
