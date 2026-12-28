//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;

namespace NosCore.GameObject.InterChannelCommunication;

public record ReleasedSession(long Id, Guid Registration);

// Whether the master answered the last time this server registered or pinged. A server that does neither
// never finds it gone and keeps asking.
public sealed class MasterLink
{
    internal readonly ConcurrentQueue<ReleasedSession> PendingReleases = new();
    private volatile bool _isLost;

    public bool IsLost
    {
        get => _isLost;
        set => _isLost = value;
    }
}
