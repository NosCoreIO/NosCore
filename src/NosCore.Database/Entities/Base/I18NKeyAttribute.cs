//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.Database.Entities.Base
{
    // The column holds the key of a text in the named table. The DTO gets the key alone: a text the
    // servers read for every row is an I18NString instead.
    [AttributeUsage(AttributeTargets.Property)]
    public class I18NKeyAttribute(Type type) : Attribute
    {
        public Type Type { get; } = type;
    }
}
