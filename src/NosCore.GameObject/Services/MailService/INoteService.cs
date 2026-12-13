//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MailService
{
    public interface INoteService
    {
        Task ReadAsync(ClientSession session, MailBoxType box, long id);

        Task DeleteAsync(ClientSession session, MailBoxType box, long id);

        Task SendAsync(ClientSession session, string? receiverName, string? title, string? text);
    }
}
