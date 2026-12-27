//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MinilandService;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.EngagementService
{
    public sealed class EngagementService(ISignUpService signUps, IMinilandRegistry minilands) : IEngagementService, ISingletonService
    {
        private static readonly Engagement[] All = Enum.GetValues<Engagement>();

        public IEnumerable<Engagement> Of(PlayerComponentBundle player) => All.Where(engagement => Is(player, engagement));

        public Ruling? RefusalFor(PlayerComponentBundle player, Undertaking undertaking)
        {
            foreach (var engagement in All)
            {
                if (undertaking.While(engagement) is { IsRefused: true } refusal && Is(player, engagement))
                {
                    return refusal;
                }
            }

            return null;
        }

        private bool Is(PlayerComponentBundle player, Engagement engagement) => engagement switch
        {
            Engagement.InInstance => player.MapInstance is not { } map
                || (!map.Kind.IsOpenWorld && map.MapInstanceType != MapInstanceType.ArenaInstance && !IsMiniland(map)),
            Engagement.InMiniland => player.MapInstance is { } map && IsMiniland(map),
            Engagement.InArena => player.MapInstance is { MapInstanceType: MapInstanceType.ArenaInstance },
            Engagement.Fallen => !player.IsAlive,
            Engagement.InRaidTeam => player.Group.Type != GroupType.Group || player.Group.Raid != null,
            Engagement.KeepingShop => player.InShop,
            Engagement.Trading => player.InExchange,
            Engagement.FightingArenaMatch => player.TalentArenaTeam != null,
            Engagement.WaitingForArenaMatch or Engagement.SignedUpForMiniGame or Engagement.SignedUpForBattle =>
                signUps.Holds(player.CharacterId, engagement),
            Engagement.InParty => player.Group is { Type: GroupType.Group, Raid: null, Count: > 1 },
            _ => throw new ArgumentOutOfRangeException(nameof(engagement), engagement, null),
        };

        private bool IsMiniland(MapInstance map) => minilands.GetByMapInstanceId(map.MapInstanceId) != null;
    }
}
