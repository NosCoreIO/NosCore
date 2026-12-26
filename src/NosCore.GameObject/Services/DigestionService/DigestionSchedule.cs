//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;

namespace NosCore.GameObject.Services.DigestionService
{
    // HP and MP add up slot by slot. A fruit meal spreads all the SP still owed over five fresh ticks.
    public sealed class DigestionSchedule
    {
        public const int TickCount = 5;

        private const int SpLimit = 6000;
        private readonly (int Hp, int Mp, int Sp)[] _ticks = new (int, int, int)[TickCount];

        public bool IsEmpty => _ticks.All(t => t == (0, 0, 0));

        public bool HasHpOrMp => _ticks.Any(t => t.Hp != 0 || t.Mp != 0);

        public bool TryAddSp(int points)
        {
            var left = _ticks.Sum(t => t.Sp);
            if (left >= SpLimit)
            {
                return false;
            }

            var total = left + Math.Min(points, SpLimit - left);
            for (var i = 0; i < TickCount; i++)
            {
                _ticks[i].Sp = total / TickCount;
            }

            _ticks[^1].Sp += total % TickCount;
            return true;
        }

        public void Add(int hpPerTick, int mpPerTick)
        {
            for (var i = 0; i < TickCount; i++)
            {
                _ticks[i].Hp += hpPerTick;
                _ticks[i].Mp += mpPerTick;
            }
        }

        public bool WouldExceed(int hpPerTick, int mpPerTick, int cap) =>
            _ticks.Any(t => t.Hp + hpPerTick > cap || t.Mp + mpPerTick > cap);

        public (int Hp, int Mp, int Sp) Tick(int cap = int.MaxValue)
        {
            var due = _ticks[0];
            Array.Copy(_ticks, 1, _ticks, 0, TickCount - 1);
            _ticks[^1] = default;
            return (Math.Min(due.Hp, cap), Math.Min(due.Mp, cap), due.Sp);
        }

        public void Clear() => Array.Clear(_ticks);
    }
}
