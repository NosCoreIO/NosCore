//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace NosCore.Data.Dto
{
    public static class StaticDtoExtension
    {
        public static IReadOnlySet<Type> GetI18NSources(Type staticDto) =>
            staticDto.GetProperties()
                .Select(property => property.GetCustomAttribute<I18NFromAttribute>()?.Type)
                .OfType<Type>()
                .ToHashSet();

        public static I18NString Translate(
            this IDictionary<Type, Dictionary<string, Dictionary<RegionType, II18NDto>>> langDictionary,
            Type source, string key, IReadOnlyList<RegionType> regions)
        {
            var text = new I18NString();
            if (!langDictionary[source].TryGetValue(key, out var translations))
            {
                return text;
            }

            foreach (var region in regions)
            {
                if (translations.TryGetValue(region, out var translation))
                {
                    text[region] = translation.Text;
                }
            }

            return text;
        }
    }
}
