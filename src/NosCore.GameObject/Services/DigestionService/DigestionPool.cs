//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Services.DigestionService
{
    // What snacks still owe, shared by all of them: each new one spreads the whole of it over five ticks again.
    // A bar's ticks run until its share is gone, so a total that five does not divide pays a sixth full tick.
    public sealed class DigestionPool
    {
        private Share _hp;
        private Share _mp;

        public bool IsEmpty => _hp.Left == 0 && _mp.Left == 0;

        public int MpLeft => _mp.Left;

        public void Add(int hp, int mp)
        {
            _hp = _hp.With(hp);
            _mp = _mp.With(mp);
        }

        public (int Hp, int Mp) Tick()
        {
            var due = (_hp.PerTick, _mp.PerTick);
            _hp = _hp.AfterTick();
            _mp = _mp.AfterTick();
            return due;
        }

        private readonly record struct Share(int Left, int PerTick)
        {
            public Share With(int amount)
            {
                var total = Left + amount;
                var perTick = total / DigestionSchedule.TickCount;
                return perTick == 0 ? default : new Share(total, perTick);
            }

            public Share AfterTick() => Left <= PerTick ? default : this with { Left = Left - PerTick };
        }
    }
}
