//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // The points of the Mission Clear window. Every traced clear (62 of them, levels 6 to 90, time-spaces 0 to 46,
    // 68, 404 to 407, 518 and 624 to 628) fits it: the running score, then for each Perfect stamp a share of
    // that score rounded down on its own, then 5 points for each whole percent of the clock left, and the
    // level penalty taking its share of the total rounded down.
    public static class TimeSpaceClearPoints
    {
        private const int AllMonstersKilledPercent = 30;
        private const int AllRoomsExploredPercent = 10;
        private const int AllNpcsKeptPercent = 30;
        private const int PointsPerPercentOfClockLeft = 5;

        // Perfect is the score's three stamps: every monster killed, every room explored, every NPC kept.
        public static int Total(int runningScore, IReadOnlyList<bool> perfect, int percentOfClockLeft)
        {
            var total = runningScore;
            total += perfect[0] ? runningScore * AllMonstersKilledPercent / 100 : 0;
            total += perfect[1] ? runningScore * AllRoomsExploredPercent / 100 : 0;
            total += perfect[2] ? runningScore * AllNpcsKeptPercent / 100 : 0;
            return total + PointsPerPercentOfClockLeft * Math.Clamp(percentOfClockLeft, 0, 100);
        }

        public static int AfterPenalty(int total, int penaltyPercent) => total - total * penaltyPercent / 100;
    }
}
