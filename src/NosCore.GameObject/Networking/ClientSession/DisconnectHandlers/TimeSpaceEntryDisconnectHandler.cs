//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Services.ScriptedInstanceService;

namespace NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;

// A connection lost at the starting point costs no more than leaving from there.
public class TimeSpaceEntryDisconnectHandler(IInstanceExitService instanceExit) : ISessionDisconnectHandler
{
    // Before the player leaves the room that tells which time-space it was.
    public int Order => -10;
    public bool BeforeHandOver => false;

    public Task HandleDisconnectAsync(ClientSession session) =>
        session.HasPlayerEntity ? instanceExit.ReturnEntryItemsAsync(session) : Task.CompletedTask;
}
