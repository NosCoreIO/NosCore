//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.IO;
using System.Threading.Tasks;

namespace NosCore.Core
{
    // Logging may not be configured yet when a host fails to build, so failures go to stderr.
    public static class ProcessBoundary
    {
        public static Task RunAsync(Func<Task> run, bool holdConsoleOnFailure) =>
            RunAsync<OperatorMessageNeverThrown>(run, holdConsoleOnFailure);

        // TExplained already tells the operator what to do, so only its message is written.
        public static async Task RunAsync<TExplained>(Func<Task> run, bool holdConsoleOnFailure)
            where TExplained : Exception
        {
            var exitCode = await RunAsync<TExplained>(run, Console.Error);
            if (exitCode == 0)
            {
                return;
            }

            Environment.ExitCode = exitCode;
            if (holdConsoleOnFailure && !Console.IsInputRedirected)
            {
                Console.ReadLine();
            }
        }

        // Returns the exit code instead of setting it, so the process-wide state stays with the caller.
        public static Task<int> RunAsync(Func<Task> run, TextWriter error) =>
            RunAsync<OperatorMessageNeverThrown>(run, error);

        public static async Task<int> RunAsync<TExplained>(Func<Task> run, TextWriter error)
            where TExplained : Exception
        {
            try
            {
                await run();
                return 0;
            }
            catch (TExplained explained)
            {
                await error.WriteLineAsync(explained.Message);
            }
            catch (Exception ex)
            {
                await error.WriteLineAsync(ex.ToString());
            }

            return 1;
        }

        private sealed class OperatorMessageNeverThrown : Exception;
    }
}
