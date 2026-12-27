//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.AuthService;
using NodaTime;
using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub
{
    public class AuthHub(IAuthCodeService authCodeService, MasterClientList masterClientList, IClock clock) : IAuthHub
    {
        public Task<string?> GetAwaitingConnectionAsync(string? id, string? token, int sessionId)
        {
            if (token == null || token == "NONE_SESSION_TICKET")
            {
                return Task.FromResult<string?>(null);
            }

            var authCode = HexStringToString(token);
            var username = authCode == null ? null : authCodeService.ConsumeAuthCode(authCode);
            if (username == null)
            {
                return Task.FromResult<string?>(null);
            }

            authCodeService.MarkReadyForAuth(username, sessionId, true);
            return Task.FromResult<string?>(username);
        }

        public Task<WorldEntryGrant?> RedeemWorldEntryAsync(string accountName, int sessionId)
        {
            return Task.FromResult(authCodeService.ConsumeReadyForAuth(accountName, sessionId));
        }

        public Task<bool> ReserveChannelChangeAsync(string accountName, long channelId, int sessionId, bool mfaValidated, bool ignoreLimit)
        {
            var channel = masterClientList.Channels.Values.FirstOrDefault(c => c.Id == channelId);
            if (channel == null)
            {
                return Task.FromResult(false);
            }

            var subscribers = masterClientList.ConnectedAccounts.Values.SelectMany(accounts => accounts.Values).ToList();
            var connected = subscribers
                .Where(s => s.ChannelId == channelId)
                .Select(s => s.Name)
                .OfType<string>();
            if (!authCodeService.TryReserveChannelChange(accountName, channelId, sessionId, mfaValidated,
                    connected, ignoreLimit ? int.MaxValue : channel.ConnectedAccountLimit))
            {
                return Task.FromResult(false);
            }

            masterClientList.Expect(subscribers.FirstOrDefault(s => s.Name == accountName)?.ConnectedCharacter,
                clock.GetCurrentInstant() + AuthCodeService.ChannelChangeLifetime);
            return Task.FromResult(true);
        }

        public Task CancelChannelChangeAsync(string accountName)
        {
            authCodeService.CancelChannelChange(accountName);
            return Task.CompletedTask;
        }

        public Task<WorldEntryGrant?> RedeemChannelChangeAsync(string accountName, int sessionId) =>
            throw new InvalidOperationException("The master server is not a channel");

        public Task<WorldEntryGrant?> RedeemChannelChangeAsync(string channelKey, string accountName, int sessionId)
        {
            return Task.FromResult(masterClientList.Channels.TryGetValue(channelKey, out var channel)
                ? authCodeService.ConsumeChannelChange(accountName, channel.Id, sessionId)
                : null);
        }

        private static string? HexStringToString(string hexString)
        {
            // Older clients hex-encoded each ASCII char of the auth code (36
            // GUID chars → 72 hex chars); modern builds hand the raw GUID
            // string straight through. Detect the GUID form via the dashes
            // so Convert.ToByte doesn't choke on them.
            if (Guid.TryParse(hexString, out _))
            {
                return hexString;
            }

            if (hexString.Length % 2 != 0 || !hexString.All(Uri.IsHexDigit))
            {
                return null;
            }

            var bb = Enumerable.Range(0, hexString.Length)
                .Where(x => x % 2 == 0)
                .Select(x => Convert.ToByte(hexString.Substring(x, 2), 16))
                .ToArray();
            return Encoding.UTF8.GetString(bb);
        }

        public Task StoreAuthCodeAsync(string authCode, string accountName)
        {
            authCodeService.StoreAuthCode(authCode, accountName);
            return Task.CompletedTask;
        }

        public Task<bool> TryPasswordGuessAsync(string accountName, string address) =>
            Task.FromResult(authCodeService.TryPasswordGuess(accountName, address));

        public Task ClearPasswordGuessesAsync(string accountName, string address)
        {
            authCodeService.ClearPasswordGuesses(accountName, address);
            return Task.CompletedTask;
        }

        public Task<bool> RedeemMfaCodeAsync(string accountName, long? timeSlice) =>
            Task.FromResult(authCodeService.RedeemMfaCode(accountName, timeSlice));

        // A login with the password itself: the second factor is still to be asked in the world.
        public Task SetAwaitingWorldEntryAsync(string accountName, int sessionId)
        {
            authCodeService.MarkReadyForAuth(accountName, sessionId, false);
            return Task.CompletedTask;
        }

        public Task RegisterSessionIpAsync(string accountName, Guid registration, string ipAddress)
        {
            authCodeService.RegisterSessionIp(accountName, registration, ipAddress);
            return Task.CompletedTask;
        }

        public Task UnregisterSessionIpAsync(string accountName, Guid registration)
        {
            authCodeService.UnregisterSessionIp(accountName, registration);
            return Task.CompletedTask;
        }

        public Task<string?> GetSessionIpAsync(string accountName)
        {
            return Task.FromResult(authCodeService.GetSessionIp(accountName));
        }
    }
}
