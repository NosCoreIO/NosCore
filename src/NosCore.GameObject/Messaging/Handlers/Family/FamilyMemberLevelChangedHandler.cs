//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;

namespace NosCore.GameObject.Messaging.Handlers.Family
{
    [UsedImplicitly]
    public sealed class FamilyMemberLevelChangedHandler(ISessionRegistry sessionRegistry, IPubSubHub pubSubHub)
    {
        [UsedImplicitly]
        public async Task Handle(FamilyMemberLevelChangedEvent evt)
        {
            if (sessionRegistry.Character(evt.CharacterId) is { Family: { } family } player)
            {
                await pubSubHub.AnnounceAsync(new FamilyMemberLevelData
                {
                    FamilyId = family.FamilyId,
                    CharacterId = player.CharacterId,
                    Level = player.Level,
                    HeroLevel = player.HeroLevel
                });
            }
        }
    }
}
