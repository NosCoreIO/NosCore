//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

public record struct Act4RecordComponent(int Act4Kill, int Act4Dead, int Act4Points, Instant Act4ResetAt,
    int MonthlyAct4Points = 0, int LastMonthAct4Points = 0);
