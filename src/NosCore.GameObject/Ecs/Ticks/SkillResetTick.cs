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
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Ecs.Ticks;

[MapTick(190)]
public sealed class SkillResetTick(ISessionRegistry sessionRegistry, ILogger<SkillResetTick> logger,
    ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IMapTick
{
    private readonly SkillResetSystem _system = new();
    private readonly List<(Entity Entity, long CastId)> _readySkills = new();
    private readonly List<(long OwnerId, short Slot)> _readyPetSlots = new();

    public async Task TickAsync(MapInstance map, Instant now)
    {
        _readySkills.Clear();
        _system.TakeReady(map.EcsWorld, now, _readySkills);
        foreach (var (entity, castId) in _readySkills)
        {
            var character = new PlayerComponentBundle(entity, map.EcsWorld);
            if (character.IsDisconnecting)
            {
                continue;
            }

            try
            {
                await character.SendPacketAsync(new SkillResetPacket { CastId = castId });
            }
            catch (Exception e)
            {
                logger.LogWarning(e, logLanguage[LogLanguageKey.SKILL_COOLDOWN_RESET_FAILED], castId);
            }
        }

        _readyPetSlots.Clear();
        _system.TakeReadyPetSlots(map.EcsWorld, now, _readyPetSlots);
        foreach (var (ownerId, slot) in _readyPetSlots)
        {
            if (sessionRegistry.GetSenderByCharacterId(ownerId) is not { } owner)
            {
                continue;
            }

            try
            {
                await owner.SendPacketAsync(new PetsrPacket { Slot = slot });
            }
            catch (Exception e)
            {
                logger.LogWarning(e, logLanguage[LogLanguageKey.PET_SKILL_COOLDOWN_RESET_FAILED], slot);
            }
        }
    }
}
