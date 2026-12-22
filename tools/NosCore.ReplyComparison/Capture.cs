//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NosCore.ReplyComparison;

public readonly record struct CapturedLine(TimeSpan Time, bool FromClient, string Packet);

// Reads the text files a packet logger writes: "[time] [World] [Client|Server] packet", or the time, R or S,
// the server and the packet between tabs. Every other line is skipped.
public static partial class Capture
{
    [GeneratedRegex(@"^(?:\[(?<time>[\d:.]+)\] \[World\] \[(?<side>Client|Server)\] |(?<time>[\d:.]+)\s*\t(?<side>[RS])\s*\tW\s*\t)(?<packet>.+)$")]
    private static partial Regex LineFormat { get; }

    public static IEnumerable<IReadOnlyList<CapturedLine>> ReadFolder(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".txt" or ".log")
            .Order(StringComparer.Ordinal)
            .Select(file => Read(File.ReadLines(file, Encoding.Latin1)))
            .Where(lines => lines.Count > 0);

    public static IReadOnlyList<CapturedLine> Read(IEnumerable<string> lines)
    {
        var captured = new List<CapturedLine>();
        var day = TimeSpan.Zero;
        foreach (var line in lines)
        {
            if (LineFormat.Match(line.TrimEnd()) is { Success: true } match
                && TimeSpan.TryParse(match.Groups["time"].Value, CultureInfo.InvariantCulture, out var time))
            {
                // Only a new day turns the clock back this far.
                if (captured.Count > 0 && captured[^1].Time - (day + time) > TimeSpan.FromHours(12))
                {
                    day += TimeSpan.FromDays(1);
                }

                captured.Add(new CapturedLine(day + time, match.Groups["side"].Value is "Client" or "S", match.Groups["packet"].Value));
            }
        }

        return captured;
    }
}
