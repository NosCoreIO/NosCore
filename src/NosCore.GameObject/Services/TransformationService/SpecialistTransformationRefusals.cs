//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.TransformationService;

public static class SpecialistTransformationRefusals
{
    // The line the player sees when a toggle did not go through, or null when it did.
    public static MsgiPacket? Refusal(this SpecialistTransformationResult result) => result switch
    {
        SpecialistOnCooldown(var secondsLeft) => I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantTrasformWithSideEffect, 4, secondsLeft),
        SpecialistCardLocked(var secondsLeft) => I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantRemoveSpecialistWithSideEffect, 4, secondsLeft),
        SpecialistTransformationOutcome.NoSpecialistCardEquipped => I18NPackets.Msgi(MessageType.Default, Game18NConstString.NoSpecialistCardEquipped),
        SpecialistTransformationOutcome.InVehicle => I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantUseInVehicle),
        SpecialistTransformationOutcome.NoPoints => I18NPackets.Msgi(MessageType.Default, Game18NConstString.ZeroPointsTransformationCancelled),
        SpecialistTransformationOutcome.SkillsCoolingDown => I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanTransformWithCooldownComplete),
        SpecialistTransformationOutcome.TransformWhileCasting => I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantTransfromWhileUsingSkill),
        SpecialistTransformationOutcome.OutsideItsTimeSpace => I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantTransformHere),
        SpecialistTransformationOutcome.CancelWhileCasting => I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantCancelWhileUsingSkill),
        SpecialistTransformationOutcome.UnderBadEffect => I18NPackets.Msgi(MessageType.Default, Game18NConstString.CantReverseWithBadEffect),
        _ => null,
    };
}
