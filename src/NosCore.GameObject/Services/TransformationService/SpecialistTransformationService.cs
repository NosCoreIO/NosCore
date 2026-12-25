//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using System.Linq;
using NosCore.GameObject.Services.InventoryService;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Packets.ClientPackets.Specialists;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Specialists;
using NosCore.Packets.ServerPackets.UI;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.TransformationService;

public sealed record SpecialistOnCooldown(short SecondsLeft);

public sealed record SpecialistCardLocked(short SecondsLeft);

public union SpecialistTransformationResult(SpecialistOnCooldown, SpecialistCardLocked, SpecialistTransformationOutcome);

public sealed record SpecialistPointsSpent(SpecialistInstance Card);

public union SpecialistPointsResult(SpecialistPointsSpent, SpecialistPointsOutcome);

public interface ISpecialistTransformationService
{
    // Takes the worn specialist off, starts the transformation bar, or, once the bar has run,
    // transforms.
    Task<SpecialistTransformationResult> ToggleAsync(ClientSession session, bool barCompleted);

    // Ends the transformation before the worn card comes off, and keeps the card on while the
    // transformation's side effect lasts.
    Task<SpecialistTransformationResult> TakeOffCardAsync(ClientSession session);

    Task<SpecialistPointsResult> SpendPointsAsync(ClientSession session, long? transportId, short damage,
        short defence, short element, short hp);

    // Spends a second's worth of specialist points while the transformed character is fighting,
    // and ends the transformation once both pools are empty.
    Task DrainPointsAsync(ClientSession session);

    // Ends the transformation of a card lent for one time-space once its wearer is no longer in that time-space.
    Task EndOutsideItsTimeSpaceAsync(ClientSession session);
}

public sealed class SpecialistTransformationService(IClock clock, ITransformationService transformationService,
        ISpecialistCardService specialistCardService,
        ISkillCastService skillCastService, IBuffService buffService, IScriptedInstanceService scriptedInstanceService,
        IOptions<WorldConfiguration> worldConfiguration)
    : ISpecialistTransformationService
{
    private static readonly Duration CombatWindow = Duration.FromSeconds(15);
    private const byte DrainSecondsPerPacket = 5;

    public async Task<SpecialistTransformationResult> ToggleAsync(ClientSession session, bool barCompleted)
    {
        var character = session.Character;
        if (character.IsSitting || character.MapInstance is { Kind.AllowsTransforming: false })
        {
            return SpecialistTransformationOutcome.Ignored;
        }

        if (character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance
            is not SpecialistInstance specialistInstance)
        {
            return SpecialistTransformationOutcome.NoSpecialistCardEquipped;
        }

        if (character is { IsVehicled: true, UseSp: true })
        {
            return SpecialistTransformationOutcome.InVehicle;
        }

        var currentRunningSeconds = (clock.GetCurrentInstant() - character.LastSp).TotalSeconds;

        if (skillCastService.IsCasting(character))
        {
            return character.UseSp
                ? SpecialistTransformationOutcome.CancelWhileCasting
                : SpecialistTransformationOutcome.TransformWhileCasting;
        }

        if (character.UseSp)
        {
            if (buffService.GetActiveBuffs(character).Any(buff => buff.BuffType == BuffType.Bad))
            {
                return SpecialistTransformationOutcome.UnderBadEffect;
            }

            character.LastSp = clock.GetCurrentInstant();
            await transformationService.RemoveSpAsync(session);
            return SpecialistTransformationOutcome.Handled;
        }

        if (skillCastService.IsAnySkillCoolingDown(character))
        {
            return SpecialistTransformationOutcome.SkillsCoolingDown;
        }

        if ((character.SpPoint == 0) && (character.SpAdditionPoint == 0))
        {
            return SpecialistTransformationOutcome.NoPoints;
        }

        if (currentRunningSeconds < character.SpCooldown)
        {
            return new SpecialistOnCooldown((short)(character.SpCooldown - (int)Math.Round(currentRunningSeconds)));
        }

        if (specialistInstance.Item.TransformsOnlyInTimeSpace is { } timeSpace && !IsIn(character, timeSpace))
        {
            return SpecialistTransformationOutcome.OutsideItsTimeSpace;
        }

        if (barCompleted)
        {
            if (character.TryCompleteDelay(DelayPacketType.Locomotion, specialistInstance.Id, clock.GetCurrentInstant()))
            {
                await transformationService.ChangeSpAsync(session);
            }

            return SpecialistTransformationOutcome.Handled;
        }

        await character.StartDelayAsync(new DelayPacket
        {
            Type = DelayPacketType.Locomotion,
            Delay = 5000,
            Packet = new SpTransformPacket { Type = SlPacketType.WearSpAndTransform }
        }, specialistInstance.Id, clock.GetCurrentInstant());
        return SpecialistTransformationOutcome.Handled;
    }

    public async Task EndOutsideItsTimeSpaceAsync(ClientSession session)
    {
        var character = session.Character;
        if (!character.UseSp
            || character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance
                is not SpecialistInstance { Item.TransformsOnlyInTimeSpace: { } timeSpace }
            || IsIn(character, timeSpace))
        {
            return;
        }

        character.LastSp = clock.GetCurrentInstant();
        await transformationService.RemoveSpAsync(session);
    }

    public async Task<SpecialistTransformationResult> TakeOffCardAsync(ClientSession session)
    {
        var character = session.Character;
        if (character.UseSp)
        {
            return await ToggleAsync(session, true);
        }

        var elapsedSeconds = (clock.GetCurrentInstant() - character.LastSp).TotalSeconds;
        return elapsedSeconds < character.SpCooldown
            ? new SpecialistCardLocked((short)(character.SpCooldown - (int)Math.Round(elapsedSeconds)))
            : SpecialistTransformationOutcome.Handled;
    }

    public async Task<SpecialistPointsResult> SpendPointsAsync(ClientSession session, long? transportId, short damage,
        short defence, short element, short hp)
    {
        var character = session.Character;
        if (!character.UseSp
            || character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance
                is not SpecialistInstance specialist
            || transportId != specialist.TransportId)
        {
            return SpecialistPointsOutcome.CardNotWorn;
        }

        if (!specialistCardService.TrySpendPoints(specialist, damage, defence, element, hp))
        {
            return SpecialistPointsOutcome.Refused;
        }

        return new SpecialistPointsSpent(specialist);
    }

    public async Task DrainPointsAsync(ClientSession session)
    {
        var character = session.Character;
        var now = clock.GetCurrentInstant();
        var specialist = character.UseSp && character.IsAlive && !character.IsVehicled && now - character.LastAttack <= CombatWindow
            ? character.Inventory.LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)?.ItemInstance
                as SpecialistInstance
            : null;
        var draining = specialist is { Item.SpType: > 0 };
        if (draining != character.IsDrainingPoints)
        {
            character.IsDrainingPoints = draining;
            await session.SendPacketAsync(new ScpIndicatorPacket { IsDraining = draining });
            if (!draining && character.UnsentDrainSeconds > 0)
            {
                character.UnsentDrainSeconds = 0;
                await session.SendPacketAsync(character.GenerateSpPoint(worldConfiguration));
            }
        }

        if (specialist is not { Item.SpType: > 0 })
        {
            return;
        }

        var cost = specialist.Item.SpType;
        var fromBasic = Math.Min(cost, character.SpPoint);
        character.SpPoint -= fromBasic;
        character.SpAdditionPoint = Math.Max(0, character.SpAdditionPoint - (cost - fromBasic));
        var emptied = character.SpPoint == 0 && character.SpAdditionPoint == 0;
        if (emptied)
        {
            character.LastSp = now;
            await transformationService.RemoveSpAsync(session);
        }

        character.UnsentDrainSeconds++;
        if (!emptied && character.UnsentDrainSeconds < DrainSecondsPerPacket)
        {
            return;
        }

        character.UnsentDrainSeconds = 0;
        await session.SendPacketAsync(character.GenerateSpPoint(worldConfiguration));
    }

    private bool IsIn(PlayerComponentBundle character, short timeSpace) =>
        scriptedInstanceService.TimeSpaceOf(character.MapInstance.MapInstanceId) == timeSpace;
}
