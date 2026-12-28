//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;

namespace NosCore.GameObject.Networking.ClientSession;

public interface ISessionDisconnectHandler
{
    int Order => 0;

    // A hand-over can still fail at the save. Only steps whose changes belong in that save run ahead of it.
    bool BeforeHandOver => Order < 0;

    // After the packet timeout these steps can still run while the destination is being reserved.
    bool DuringHandOver => Order < 0 && !BeforeHandOver;

    Task HandleDisconnectAsync(ClientSession session);
}
