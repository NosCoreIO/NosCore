//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ComplimentService;

public interface IComplimentService
{
    Task<ComplimentResult> ComplimentAsync(PlayerComponentBundle character, long targetCharacterId);
}

public sealed class ComplimentService(IClock clock, ISessionRegistry sessionRegistry, List<MapTypeMapDto> mapTypeMaps,
    ILevelRequirementService levelRequirementService)
    : IComplimentService
{
    private static readonly Duration DelayAfterConnection = Duration.FromMinutes(60);

    public async Task<ComplimentResult> ComplimentAsync(PlayerComponentBundle character, long targetCharacterId)
    {
        if (targetCharacterId == character.CharacterId
            || !sessionRegistry.TryGetCharacter(s => s.CharacterId == targetCharacterId, out var target))
        {
            return ComplimentOutcome.NoTarget;
        }

        var mapId = character.MapInstance.Map.MapId;
        if (mapTypeMaps.Any(m => m.MapId == mapId
                && m.MapTypeId is MapTypeType.Act4 or MapTypeType.Act42))
        {
            return ComplimentOutcome.InGlacernon;
        }

        if (character.Level < levelRequirementService.ComplimentLevel)
        {
            return ComplimentOutcome.LevelTooLow;
        }

        var now = clock.GetCurrentInstant();
        var availableAt = character.ConnectedAt + DelayAfterConnection;
        if (now < availableAt)
        {
            return new ComplimentTooSoon((long)Math.Ceiling((availableAt - now).TotalMinutes));
        }

        var account = character.Account;
        if (account.LastCompliment is { } last && last.InUtc().Date == now.InUtc().Date)
        {
            return ComplimentOutcome.AlreadyComplimentedToday;
        }

        account.LastCompliment = now;
        // The target can stand on another map, which a map's work may not write to, and be complimented by
        // several players at once.
        await MapExecutor.StepAwayAsync(() =>
        {
            target.Update(static (ref ReputationComponent record) => record.Compliment++);
            return Task.CompletedTask;
        });
        return new Complimented(target);
    }
}
