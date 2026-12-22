//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.Packets.ServerPackets.Relations;
using System.Collections.Generic;
using System.Linq;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FriendService;

public sealed class FriendListService(IFriendHub friendHub, IPubSubHub pubSubHub) : IFriendListService, ISingletonService
{
    public async Task RefreshAsync(PlayerComponentBundle player)
    {
        var friends = await friendHub.GetFriendsAsync(player.CharacterId);
        if (player.HasLeft)
        {
            return;
        }

        await RememberSpouseAsync(player, friends.FirstOrDefault(f => f.RelationType == CharacterRelationType.Spouse)?.CharacterId);
        var friendSubPackets = new List<FinitSubPacket?>();
        if (friends.Count > 0)
        {
            var online = (await pubSubHub.GetSubscribersAsync())
                .Select(s => s.ConnectedCharacter?.Id)
                .OfType<long>()
                .ToHashSet();

            friendSubPackets.AddRange(friends.Select(relation => new FinitSubPacket
            {
                CharacterId = relation.CharacterId,
                RelationType = relation.RelationType,
                IsOnline = online.Contains(relation.CharacterId),
                CharacterName = relation.CharacterName
            }));
        }

        await player.SendPacketAsync(new FinitPacket
        {
            SubPackets = friendSubPackets
        });
    }

    // The other half of a couple can stand on another map, which only that map's work may write to.
    private static Task RememberSpouseAsync(PlayerComponentBundle player, long? spouseId)
    {
        if (player.SpouseId == spouseId)
        {
            return Task.CompletedTask;
        }

        return player.MapInstance?.Executor.IsCurrent == true ? RememberAsync() : MapExecutor.StepAwayAsync(RememberAsync);

        Task RememberAsync() => player.OnPlayersMapAsync(() =>
        {
            player.SpouseId = spouseId;
            return Task.CompletedTask;
        });
    }
}
