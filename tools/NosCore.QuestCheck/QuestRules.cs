//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;

namespace NosCore.QuestCheck;

public sealed record Blocker(Missing Kind, int VNum);

// Compares what each quest asks for with what the world has.
public sealed class QuestRules(QuestWorld world)
{
    private static readonly IReadOnlySet<QuestType> Handled = typeof(IQuestTypeHandler).Assembly.GetTypes()
        .Where(type => type is { IsAbstract: false, IsInterface: false } && type.IsAssignableTo(typeof(IQuestTypeHandler)))
        .Select(type => ((IQuestTypeHandler)RuntimeHelpers.GetUninitializedObject(type)).QuestType)
        .Concat(Enum.GetValues<QuestType>().Where(type => Enum.GetValues<QuestItemSource>().Any(source => source.Feeds(type)))).ToHashSet();

    public IReadOnlyList<Blocker> BlockersOf(CheckedQuest quest) =>
        Handled.Contains(quest.Type)
            ? quest.Objectives.SelectMany(objective => BlockersOf(quest.Type, objective)).Distinct().ToList()
            : [new Blocker(Missing.Rule, (int)quest.Type)];

    public static IEnumerable<int> ItemsHandedIn(CheckedQuest quest) =>
        quest.Type is QuestType.Brings or QuestType.Use or QuestType.Required or QuestType.Needed or QuestType.Wear
            ? quest.Objectives.Select(objective => objective.ItemVNum(quest.Type)).OfType<int>()
            : [];

    private IEnumerable<Blocker> BlockersOf(QuestType type, QuestObjectiveDto objective)
    {
        switch (type)
        {
            case QuestType.Hunt or QuestType.NumberOfKill or QuestType.Capture or QuestType.CaptureWithoutGettingTheMonster
                or QuestType.Collect or QuestType.CollectInRaid:
                return Lacking(Missing.Monster, objective.FirstData, world.Creatures);
            case QuestType.Dialog1 or QuestType.Dialog2 or QuestType.UnKnow or QuestType.Inspect or QuestType.TransmitGold:
                return Lacking(Missing.Npc, objective.FirstData, world.Creatures);
            case QuestType.Brings or QuestType.Use or QuestType.Required or QuestType.Needed or QuestType.Wear:
                return Lacking(Missing.Npc, objective.NpcVNum(type), world.Creatures)
                    .Concat(Lacking(Missing.Item, objective.ItemVNum(type), world.Items));
            case QuestType.CollectMapEntity:
                return Lacking(Missing.Monster, objective.FirstData, world.Creatures)
                    .Concat(Lacking(Missing.Item, objective.ItemVNum(type), world.Items));
            case QuestType.SpecialCollect:
                return objective.FallsForTheQuest(type) ? [] : Lacking(Missing.Item, objective.ItemVNum(type), world.Items);
            case QuestType.Product:
                return Lacking(Missing.Recipe, objective.ItemVNum(type), world.ProducedItems);
            case QuestType.CatchBiggestFish:
                return Lacking(Missing.Item, objective.ItemVNum(type), world.Fish);
            case QuestType.TimesSpace or QuestType.TsPoint or QuestType.CollectInTs:
                return Lacking(Missing.TimeSpace, objective.FirstData, world.TimeSpaces);
            case QuestType.WinRaid:
                return Lacking(Missing.Raid, objective.FirstData, world.Raids)
                    .Concat(Lacking(Missing.Npc, objective.NpcVNum(type), world.Creatures));
            default:
                return [];
        }
    }

    private static IEnumerable<Blocker> Lacking(Missing kind, int? vNum, IReadOnlySet<int> present) =>
        vNum is { } wanted && !present.Contains(wanted) ? [new Blocker(kind, wanted)] : [];
}
