//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Services.ChatService
{
    public static class ChatLine
    {
        // The client cuts every line typed in the chat box to this length before sending it.
        public const int MaxLength = 60;

        public static string Clip(string? text)
        {
            var line = text ?? "";
            return line.Length > MaxLength ? line[..MaxLength] : line;
        }
    }
}
