//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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
    }
}
