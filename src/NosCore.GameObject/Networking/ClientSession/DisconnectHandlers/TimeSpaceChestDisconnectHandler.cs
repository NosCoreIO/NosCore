//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Services.ScriptedInstanceService;

namespace NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;

// A won chest is handed over to whoever leaves without opening it, a dropped connection included.
public class TimeSpaceChestDisconnectHandler(ITimeSpaceRewardService chest) : ISessionDisconnectHandler
{
    // Before the player leaves the room the chest stands in.
    public int Order => -10;
    // The claim is final and the chest may only be ready by the time the connection closes.
    public bool BeforeHandOver => false;

    public Task HandleDisconnectAsync(ClientSession session) =>
        session.HasPlayerEntity ? chest.OpenChestAsync(session) : Task.CompletedTask;
}
