//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AuthService
{
    public interface IAuthCodeService
    {
        void StoreAuthCode(string authCode, string accountName);
        string? ConsumeAuthCode(string authCode);

        void MarkReadyForAuth(string accountName, long sessionId, bool mfaValidated);
        WorldEntryGrant? ConsumeReadyForAuth(string accountName, long sessionId);

        // False when the accounts connected to the channel and the places already reserved on it reach the limit.
        bool TryReserveChannelChange(string accountName, long channelId, AccountClaim source, bool mfaValidated,
            IEnumerable<string> connectedAccounts, int limit);
        bool ConfirmChannelChange(string accountName, long channelId, AccountClaim source);
        bool ReleaseChannelChange(string accountName, AccountClaim source, bool handOver);
        void CancelChannelChange(string accountName, AccountClaim source);
        Task<WorldEntryGrant?> ConsumeChannelChangeAsync(string accountName, long channelId, int sessionId);

        bool TryPasswordGuess(string accountName, string address);
        void ClearPasswordGuesses(string accountName, string address);
        bool RedeemMfaCode(string accountName, long? timeSlice);

        void RegisterSessionIp(string accountName, Guid registration, string ipAddress);
        void UnregisterSessionIp(string accountName, Guid registration);
        string? GetSessionIp(string accountName);
    }
}
