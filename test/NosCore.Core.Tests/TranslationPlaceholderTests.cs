//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Resource;
using NosCore.Shared.Enumerations;
using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace NosCore.Core.Tests
{
    [TestClass]
    public class TranslationPlaceholderTests
    {
        private static readonly Regex Placeholder = new(@"\{[^{}]*\}");

        [TestMethod]
        [DataRow(RegionType.CS)]
        [DataRow(RegionType.DE)]
        [DataRow(RegionType.ES)]
        [DataRow(RegionType.FR)]
        [DataRow(RegionType.IT)]
        [DataRow(RegionType.PL)]
        [DataRow(RegionType.TR)]
        [DataRow(RegionType.RU)]
        public void EveryTranslationKeepsTheEnglishPlaceholders(RegionType type)
        {
            var manager = LocalizedResources.ResourceManager;
            var translations = manager.GetResourceSet(new CultureInfo(type.ToString()), true, false);
            Assert.IsNotNull(translations);

            var mismatches = translations.Cast<DictionaryEntry>()
                .Select(entry => (Key: (string)entry.Key, Text: entry.Value as string))
                .Select(entry => (entry.Key, entry.Text, English: manager.GetString(entry.Key, CultureInfo.InvariantCulture)))
                .Where(entry => entry.Text != null && entry.English != null
                    && !PlaceholdersOf(entry.Text).SequenceEqual(PlaceholdersOf(entry.English)))
                .Select(entry => $"{entry.Key}: \"{entry.Text}\" does not keep the placeholders of \"{entry.English}\"")
                .OrderBy(line => line, StringComparer.Ordinal)
                .ToList();

            if (mismatches.Count != 0)
            {
                Assert.Fail(string.Join(Environment.NewLine, mismatches));
            }
        }

        private static string[] PlaceholdersOf(string? text)
        {
            return Placeholder.Matches(text ?? string.Empty).Select(match => match.Value).Distinct().OrderBy(value => value, StringComparer.Ordinal).ToArray();
        }
    }
}
