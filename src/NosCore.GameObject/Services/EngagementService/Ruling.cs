//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.EngagementService
{
    // The line is what the client says about a refusal, or null when it is not told.
    public readonly record struct Ruling(bool IsRefused, Game18NConstString? Line = null)
    {
        public static Ruling Allowed => default;

        public static Ruling Refused => new(true);

        public static Ruling RefusedWith(Game18NConstString line) => new(true, line);
    }
}
