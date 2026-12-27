//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.QuestService;

// Which DATA column holds what, per quest type, as the parsed quest data lays them out.
public static class QuestObjectiveLayout
{
    public static int? ItemVNum(this QuestObjectiveDto objective, QuestType type) => type switch
    {
        QuestType.Collect or QuestType.CollectInRaid or QuestType.CollectInTs or QuestType.Required or QuestType.Wear
            or QuestType.CollectMapEntity or QuestType.Needed or QuestType.CatchBiggestFish => objective.SecondData,
        _ => objective.FirstData
    };

    // Whether the item falls for the quest's holder alone and goes straight into its counter. A special collect quest
    // without a drop chance asks for an ordinary item instead, which is carried in the bag.
    public static bool FallsForTheQuest(this QuestObjectiveDto objective, QuestType type) =>
        type != QuestType.SpecialCollect || objective.FourthData is not null;

    public static int? NpcVNum(this QuestObjectiveDto objective, QuestType type) => type switch
    {
        QuestType.Brings or QuestType.Use => objective.SecondData,
        QuestType.Required or QuestType.Needed or QuestType.Wear => objective.FirstData,
        QuestType.WinRaid => objective.ThirdData,
        _ => null
    };

    // Hunt and Brings objectives give a range; the count is rolled between RequiredAmount and this when the quest is taken.
    public static int? MaximumAmount(this QuestObjectiveDto objective, QuestType type) => type switch
    {
        QuestType.Hunt => objective.ThirdData,
        QuestType.Brings => objective.FourthData,
        _ => null
    };

    public static int RequiredAmount(this QuestObjectiveDto objective, QuestType type) => type switch
    {
        QuestType.Collect or QuestType.CollectInRaid or QuestType.CollectInTs or QuestType.Brings or QuestType.Required
            or QuestType.CollectMapEntity or QuestType.Needed or QuestType.CatchBiggestFish => objective.ThirdData ?? 0,
        // A time-space or raid without a count is cleared once.
        QuestType.TimesSpace or QuestType.WinRaid => objective.SecondData ?? 1,
        QuestType.FlowerQuest => objective.FirstData,
        // An object without a count is inspected once.
        QuestType.Inspect => objective.ThirdData is > 0 and var times ? times : 1,
        // A hunt without a low end asks for exactly its high end.
        QuestType.Hunt => objective.SecondData ?? objective.ThirdData ?? 0,
        _ => objective.SecondData ?? 0
    };
}
