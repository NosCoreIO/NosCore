//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.LobbyService
{
    // What one activity adds to the shared lobby: how it is announced, who it invites, how its entrants are dealt
    // into matches and how each match is launched.
    public interface ILobbyActivity<TEntrant, TMatch>
    {
        TimeSpan SignUpTime { get; }

        // Loads what a run needs before anything is announced; false keeps the lobby shut.
        Task<bool> PrepareAsync();

        Task AnnounceAsync(Game18NConstString delay, int amount);

        // Invites players once the sign-up is open; false calls the run off.
        Task<bool> OpenAsync(DateTimeOffset closesAt);

        // Runs while the sign-up is open; the lobby then waits out whatever is left of it.
        Task WhileOpenAsync(ActivityLobby<TEntrant, TMatch> lobby, DateTimeOffset closesAt) => Task.CompletedTask;

        Task<IReadOnlyList<TMatch>> MatchAsync(IReadOnlyCollection<TEntrant> entrants);

        // False leaves the matches still waiting unlaunched.
        Task<bool> LaunchAsync(TMatch match);

        void Failed(Exception exception);

        void Ended()
        {
        }
    }
}
