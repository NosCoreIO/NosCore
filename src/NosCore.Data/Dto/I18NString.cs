//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.Data.Dto
{
    public class I18NString : Dictionary<RegionType, string>
    {
        private const string NoName = "NONAME";

        private static readonly RegionType[] Regions = Enum.GetValues<RegionType>();

        public I18NString() : base(Regions.Length)
        {
            foreach (var region in Regions)
            {
                Add(region, NoName);
            }
        }

        public I18NString(IEnumerable<II18NDto> translations) : this()
        {
            foreach (var translation in translations)
            {
                this[translation.RegionType] = translation.Text;
            }
        }

        public bool HasText => Values.Any(s => s != NoName);
    }
}
