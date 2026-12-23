//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NosCore.Parser.Tests
{
    internal sealed record BCardVocabularyRow(byte Type, byte SubType, bool Declared, string Effect, string Text, string Value, string UsedBy)
    {
        public short Key => (short)(Type * 100 + SubType);

        public int Uses => Carriers.Sum(c => c.Uses);

        public IEnumerable<(string Kind, int Uses)> Carriers => UsedBy
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(use => use.Split(' ')).Select(use => (use[1].TrimEnd('s'), int.Parse(use[0])));
    }

    internal static class BCardVocabulary
    {
        public static IEnumerable<BCardVocabularyRow> Read()
        {
            foreach (var line in File.ReadLines(DocumentationPaths.For("BCard.dat.md")))
            {
                var cells = line.Split('|', StringSplitOptions.TrimEntries);
                if (!line.StartsWith("| ", StringComparison.Ordinal) || cells.Length < 8 || !byte.TryParse(cells[1], out var type))
                {
                    continue;
                }

                yield return new BCardVocabularyRow(type, byte.Parse(cells[2]), cells[3] == "yes", cells[4], cells[5], cells[6], cells[7]);
            }
        }
    }
}
