//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.Messaging.Events
{
    // Something the player asked for. When the master does not answer, the raise throws, so that the player is told.
    public interface IPlayerRequestEvent : IPlayerEvent;
}
