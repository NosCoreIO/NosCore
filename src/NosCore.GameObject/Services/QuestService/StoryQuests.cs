//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.QuestService;

public static class StoryQuests
{
    // Whether one of the story's "quest" steps hands this quest out.
    public static bool HandOut(this IEnumerable<ScriptDto> scripts, short questId) => scripts.Any(s =>
        string.Equals(s.StepType, "quest", StringComparison.OrdinalIgnoreCase) && s.Argument1 == questId);
}
