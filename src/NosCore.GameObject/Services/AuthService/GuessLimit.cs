//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.AuthService
{
    // Wrong answers counted per key; once a window holds too many, even a right answer is refused
    // until the window ends. A right answer in time clears the count.
    public sealed class GuessLimit(IClock clock)
    {
        public const int WrongAnswersPerWindow = 5;

        public static readonly Duration Window = Duration.FromMinutes(5);

        private readonly object _gate = new();
        private readonly Dictionary<string, (int Count, Instant Ends)> _wrong = new();

        public bool Answer(string key, bool right)
        {
            lock (_gate)
            {
                var now = clock.GetCurrentInstant();
                foreach (var expired in _wrong.Where(entry => entry.Value.Ends <= now).Select(entry => entry.Key).ToList())
                {
                    _wrong.Remove(expired);
                }

                var wrong = _wrong.TryGetValue(key, out var current) ? current : (Count: 0, Ends: now + Window);
                if (wrong.Count >= WrongAnswersPerWindow)
                {
                    return false;
                }

                if (right)
                {
                    _wrong.Remove(key);
                    return true;
                }

                _wrong[key] = (wrong.Count + 1, wrong.Ends);
                return false;
            }
        }
    }
}
