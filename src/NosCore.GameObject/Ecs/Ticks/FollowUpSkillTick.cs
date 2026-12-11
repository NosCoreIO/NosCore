//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Arch.Core;
using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(200)]
public sealed class FollowUpSkillTick(ILogger<FollowUpSkillTick> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IMapTick
{
    private readonly FollowUpSkillSystem _system = new();
    private readonly List<Entity> _expired = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _expired.Clear();
        _system.TakeExpired(map.EcsWorld, now, _expired);
        foreach (var entity in _expired)
        {
            var character = new PlayerComponentBundle(entity, map.EcsWorld);
            if (character.IsDisconnecting)
            {
                continue;
            }

            try
            {
                await character.SendFollowUpWithdrawnAsync();
            }
            catch (Exception e)
            {
                logger.LogWarning(e, logLanguage[LogLanguageKey.MAP_LIFE_STEP_FAILED], "follow-up skills", map.Map.MapId);
            }
        }
    }
}
