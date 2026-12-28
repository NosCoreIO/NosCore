//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.AuthService;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;

[MasterHub]
public interface IAuthHub
{
    Task<string?> GetAwaitingConnectionAsync(string? name, string? packetPassword, int clientSessionSessionId);

    Task<WorldEntryGrant?> RedeemWorldEntryAsync(string accountName, int sessionId);

    // Holds a place on the first of these channels with room until the player arrives or the change expires, so two
    // moves cannot both take its last one. The channel the player went to Glacernon from comes before the others.
    // Answers the channel, or null when none of them has room.
    Task<long?> ReserveChannelChangeAsync(string accountName, List<long> channelIds, int sessionId, bool mfaValidated, bool ignoreLimit);

    Task CancelChannelChangeAsync(string accountName);

    [CallerChannel]
    Task<WorldEntryGrant?> RedeemChannelChangeAsync(string accountName, int sessionId);

    /// <summary>
    /// Push an auth code issued by the WebApi into the shared auth-code
    /// store on the MasterServer so every other process (LoginServer
    /// first) can validate it via <see cref="GetAwaitingConnectionAsync"/>.
    /// </summary>
    Task StoreAuthCodeAsync(string authCode, string accountName);

    // The caller checks the answer; the master counts the guesses, so that they are limited across every
    // server. A password guess is asked for before the check and cleared once it was right.
    Task<bool> TryPasswordGuessAsync(string accountName, string address);
    Task ClearPasswordGuessesAsync(string accountName, string address);

    // A null time slice is a wrong code.
    Task<bool> RedeemMfaCodeAsync(string accountName, long? timeSlice);

    Task SetAwaitingWorldEntryAsync(string accountName, int sessionId);

    Task RegisterSessionIpAsync(string accountName, Guid registration, string ipAddress);
    Task UnregisterSessionIpAsync(string accountName, Guid registration);
    [RetrySafe]
    Task<string?> GetSessionIpAsync(string accountName);

    // A failed release must still reach a master that was away.
    [Report]
    [CallerChannel]
    Task SessionEndedAsync(string accountName, Guid registration, long? sessionId, Occurrence ended);
}
