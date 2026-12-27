//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.CharacterService
{
    // A client only knows the letters of its own language and shows the closest one for the rest, so "Łukasz" reads
    // "Lukasz" in French, and that is what its player types or clicks.
    public static class ShownNames
    {
        public static bool IsShownAs(this string name, string typed, RegionType reader)
        {
            if (name == typed)
            {
                return true;
            }

            var letters = reader.GetEncoding();
            return letters.GetString(letters.GetBytes(name)) == typed;
        }

        // The name as it is written comes first; one that several entries share only once shown names nobody.
        public static T? FindNamed<T>(this IEnumerable<T> entries, Func<T, string?> nameOf, string typed, RegionType reader)
            where T : class
        {
            var shown = entries.Where(entry => nameOf(entry)?.IsShownAs(typed, reader) == true).ToList();
            return shown.FirstOrDefault(entry => nameOf(entry) == typed) ?? (shown.Count == 1 ? shown[0] : null);
        }
    }
}
