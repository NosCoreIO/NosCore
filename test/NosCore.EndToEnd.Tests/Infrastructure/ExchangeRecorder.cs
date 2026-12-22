//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // Writes what one client sends and receives to a file of its own, for tools/NosCore.ReplyComparison.
    internal sealed class ExchangeRecorder : IDisposable
    {
        private const string FolderVariable = "NOSCORE_E2E_RECORD_TO";

        private readonly StreamWriter _file;

        private ExchangeRecorder(string folder)
        {
            Directory.CreateDirectory(folder);
            _file = new StreamWriter(Path.Combine(folder, $"{Guid.NewGuid():N}.txt"), false, Encoding.Latin1);
        }

        public static ExchangeRecorder? Create() =>
            Environment.GetEnvironmentVariable(FolderVariable) is { Length: > 0 } folder ? new ExchangeRecorder(folder) : null;

        public void Record(string from, string line)
        {
            lock (_file)
            {
                _file.WriteLine($"[{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}] [World] [{from}] {line}");
            }
        }

        public void Dispose() => _file.Dispose();
    }
}
