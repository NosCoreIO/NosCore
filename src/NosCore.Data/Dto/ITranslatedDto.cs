//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.Data.Dto
{
    // Implemented by the generated DTOs: fills each I18NString from the table named by its
    // I18NFrom attribute, looked up by the matching I18NKey property.
    public interface ITranslatedDto
    {
        void Translate(Func<Type, string, I18NString> translate);
    }
}
