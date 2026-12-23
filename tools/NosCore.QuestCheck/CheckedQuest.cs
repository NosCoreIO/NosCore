//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;

namespace NosCore.QuestCheck;

public sealed record CheckedQuest(short Id, string Title, QuestType Type, byte LevelMinimum, IReadOnlyList<short> Next,
    IReadOnlyList<QuestObjectiveDto> Objectives);
