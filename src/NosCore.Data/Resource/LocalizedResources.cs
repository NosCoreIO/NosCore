//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.Resource
{
    // Languages is generated from Translations/<language>.json; English is the fallback for every other language.
    public sealed partial class LocalizedResources
    {
        public const string English = "en";

        private LocalizedResources()
        {
        }

        public static string? Find(string language, string key) =>
            Languages.TryGetValue(language, out var texts) && texts.TryGetValue(key, out var text) ? text : null;
    }
}
