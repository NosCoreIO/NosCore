//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.Data.Dto
{
    public class I18NString : Dictionary<RegionType, string>
    {
        private const string NoName = "NONAME";

        public I18NString()
        {
            Add(RegionType.EN, NoName);
            Add(RegionType.DE, NoName);
            Add(RegionType.FR, NoName);
            Add(RegionType.IT, NoName);
            Add(RegionType.PL, NoName);
            Add(RegionType.ES, NoName);
            Add(RegionType.CS, NoName);
            Add(RegionType.TR, NoName);
            Add(RegionType.RU, NoName);
        }

        public bool HasText => Values.Any(s => s != NoName);
    }
}
