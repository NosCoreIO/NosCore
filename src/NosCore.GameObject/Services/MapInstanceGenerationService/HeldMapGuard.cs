//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using System;
using System.Data.Common;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MapInstanceGenerationService
{
    // Reports a database command sent while a map is held: everyone on that map stands still until the database answers.
    // Debug builds of the world server run it, and an end-to-end scenario that sets it off fails.
    public sealed class HeldMapGuard(ILogger<HeldMapGuard> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : DbCommandInterceptor
    {
        private const int ShownCallers = 6;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Check();
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Check();
            return ValueTask.FromResult(result);
        }

        private void Check()
        {
            if (!MapExecutor.IsInsideAny)
            {
                return;
            }

            var callers = new StackTrace().GetFrames()
                .Select(frame => frame.GetMethod()?.DeclaringType)
                .Where(type => type != typeof(HeldMapGuard) && type?.Assembly == typeof(HeldMapGuard).Assembly)
                .Select(type => type?.FullName)
                .Distinct()
                .Take(ShownCallers);
            logger.LogError(logLanguage[LogLanguageKey.MAP_HELD_FOR_THE_DATABASE], string.Join(" < ", callers));
        }
    }
}
