//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Core.Time;
using NodaTime;
using NosCore.Algorithm.LevelRequirementService;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SaveService;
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
    ILevelRequirementService levelRequirementService, ISaveService saveService)
    : IComplimentService
{
    private static readonly Duration DelayAfterConnection = Duration.FromMinutes(60);

    public async Task<ComplimentResult> ComplimentAsync(PlayerComponentBundle character, long targetCharacterId)
    {
        if (targetCharacterId == character.CharacterId
            || sessionRegistry.GetSessionByCharacterId(targetCharacterId) is not { } targetSession)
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

        if (character.Account.LastCompliment is { } last && ServerCalendar.Local.IsSameDay(last, now))
        {
            return ComplimentOutcome.AlreadyComplimentedToday;
        }

        ComplimentResult result = ComplimentOutcome.NoTarget;
        await targetSession.TryWithPartnerAsync(async () => result = await GiveAsync(character, targetSession, now));
        return result;
    }

    // Stored for both at once: saved apart, one could keep the compliment while the other's day is given back.
    private async Task<ComplimentResult> GiveAsync(PlayerComponentBundle character, ClientSession targetSession, Instant now)
    {
        if (targetSession.IsClosing || !targetSession.TryGetCharacter(out var target) || target.IsDisconnecting)
        {
            return ComplimentOutcome.NoTarget;
        }

        var account = character.Account;
        var last = account.LastCompliment;
        var stored = false;
        account.LastCompliment = now;
        await CountAsync(target, 1, now);
        try
        {
            stored = await MapExecutor.StepAwayAsync(() => saveService.SaveTogetherAsync(character, target));
        }
        finally
        {
            if (!stored)
            {
                account.LastCompliment = last;
                await CountAsync(target, -1, now);
            }
        }

        if (!stored)
        {
            return ComplimentOutcome.NoTarget;
        }

        await target.SendPacketAsync(target.GenerateScr());
        return new Complimented(target);
    }

    // The target can stand on another map, which a map's work may not write to.
    private static Task CountAsync(PlayerComponentBundle target, short compliments, Instant now) =>
        MapExecutor.StepAwayAsync(() =>
        {
            target.StartRankingMonthIfDue(now);
            target.Update((ref ReputationComponent record) => record.Compliment += compliments);
            return Task.CompletedTask;
        });
}
