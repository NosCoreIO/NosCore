//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;

namespace NosCore.GameObject.InterChannelCommunication;

public record InterChannelNode(string ServiceName, string QueueName)
{
    public const string MasterQueue = "noscore_master";
    public const string ReportQueue = $"{MasterQueue}_reports";

    // What the master tells every channel comes in on a queue of its own: a handler of one may ask the master
    // something, and the answer must not wait behind the handlers that are waiting for theirs.
    public bool HearsNews { get; init; }

    public bool HearsReports { get; init; }

    public static string NewsQueueOf(string queueName) => $"{queueName}_news";

    public static InterChannelNode Master() => new("NosCore.MasterServer", MasterQueue) { HearsReports = true };

    public static InterChannelNode For(string serviceName, string kind, string? host, int port) =>
        new(serviceName, Sanitize($"noscore_{kind}_{host}_{port}"));

    private static string Sanitize(string name) =>
        new(name.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_').ToArray());
}
