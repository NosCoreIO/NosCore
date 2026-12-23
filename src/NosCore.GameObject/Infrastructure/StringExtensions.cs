//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Infrastructure
{
    public static class StringExtensions
    {
        // A longer text than its column holds makes the whole save fail.
        public const int ColumnLength = 255;

        public static string CutTo(this string text, int length) =>
            text.Length > length ? text[..length].TrimEnd() : text;
    }
}
