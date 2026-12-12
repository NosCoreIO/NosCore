//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Localization;
using NosCore.Data.Resource;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NosCore.Core.I18N
{
    // Reads the generated translations for the thread's UI culture, falling back to English.
    public sealed class TranslationLocalizer : IStringLocalizer<LocalizedResources>
    {
        public LocalizedString this[string name]
        {
            get
            {
                var text = Lookup(name);
                return new LocalizedString(name, text ?? name, text == null);
            }
        }

        public LocalizedString this[string name, params object[] arguments]
        {
            get
            {
                var text = Lookup(name);
                return new LocalizedString(name, text == null ? name : string.Format(CultureInfo.CurrentCulture, text, arguments), text == null);
            }
        }

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
        {
            var language = CurrentLanguage;
            var own = LocalizedResources.Languages.TryGetValue(language, out var texts)
                ? texts
                : new Dictionary<string, string>();
            var all = own.Select(text => new LocalizedString(text.Key, text.Value, false));
            if (includeParentCultures && language != LocalizedResources.English)
            {
                all = all.Concat(LocalizedResources.Languages[LocalizedResources.English]
                    .Where(text => !own.ContainsKey(text.Key))
                    .Select(text => new LocalizedString(text.Key, text.Value, false)));
            }

            return all;
        }

        private static string CurrentLanguage => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

        private static string? Lookup(string name) =>
            LocalizedResources.Find(CurrentLanguage, name) ?? LocalizedResources.Find(LocalizedResources.English, name);
    }
}
