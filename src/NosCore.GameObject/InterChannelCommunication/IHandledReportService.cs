//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication;

public interface IHandledReportService
{
    // Called inside the transaction that stores what the report changes. False when an earlier reading already did.
    Task<bool> TryBeginAsync(Occurrence occurrence);
}
