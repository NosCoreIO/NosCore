//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.ScriptedInstanceService;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.TalentArenaService
{
    public interface ITalentArenaMatchCatalog
    {
        void Add(ScriptedInstanceRun run, TalentArenaMatch match);

        void Remove(ScriptedInstanceRun run);

        IReadOnlyList<(ScriptedInstanceRun Run, TalentArenaMatch Match)> Running(ArenaKind? kind);
    }

    public sealed class TalentArenaMatchCatalog : ITalentArenaMatchCatalog, ISingletonService
    {
        private readonly ConcurrentDictionary<ScriptedInstanceRun, TalentArenaMatch> _matches = new();

        public void Add(ScriptedInstanceRun run, TalentArenaMatch match) => _matches[run] = match;

        public void Remove(ScriptedInstanceRun run) => _matches.TryRemove(run, out _);

        public IReadOnlyList<(ScriptedInstanceRun Run, TalentArenaMatch Match)> Running(ArenaKind? kind) =>
            _matches.Where(m => m.Key.EndState == null && (kind == null || m.Value.Kind == kind))
                .Select(m => (m.Key, m.Value)).ToList();
    }
}
