//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.InterChannelCommunication.Messages
{
    // News a channel handles one after the other, in the order it was sent, with other news about the same subject.
    public interface IOrderedMessage : IMessage
    {
        string Subject { get; }
    }
}
