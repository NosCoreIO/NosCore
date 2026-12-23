//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.AuthService;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;

[MasterHub]
public interface IAuthHub
{
    Task<string?> GetAwaitingConnectionAsync(string? name, string? packetPassword, int clientSessionSessionId);

    Task<WorldEntryGrant?> RedeemWorldEntryAsync(string accountName, int sessionId);

    // Holds a place on the destination until the player arrives or the change expires, so two moves
    // cannot both take its last one.
    Task<bool> ReserveChannelChangeAsync(string accountName, long channelId, int sessionId, bool mfaValidated, bool ignoreLimit);

    Task CancelChannelChangeAsync(string accountName);

    [CallerChannel]
    Task<WorldEntryGrant?> RedeemChannelChangeAsync(string accountName, int sessionId);

    /// <summary>
    /// Push an auth code issued by the WebApi into the shared auth-code
    /// store on the MasterServer so every other process (LoginServer
    /// first) can validate it via <see cref="GetAwaitingConnectionAsync"/>.
    /// </summary>
    Task StoreAuthCodeAsync(string authCode, string accountName);

    // The caller checks the answer; the master says whether it may count, so that guesses are
    // limited across every server. A null time slice is a wrong code.
    Task<bool> RedeemPasswordAsync(string accountName, string address, bool matches);
    Task<bool> RedeemMfaCodeAsync(string accountName, long? timeSlice);

    Task SetAwaitingWorldEntryAsync(string accountName, int sessionId);

    Task RegisterSessionIpAsync(string accountName, Guid registration, string ipAddress);
    Task UnregisterSessionIpAsync(string accountName, Guid registration);
    [RetrySafe]
    Task<string?> GetSessionIpAsync(string accountName);
}
