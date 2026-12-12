//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;

public record PingChannelRequest(string ChannelKey) : IMasterRequest;

// Its own type rather than Reply<bool> so logger.yml can drop the per-second heartbeat logs alone.
public record PingChannelReply(bool IsRegistered);
