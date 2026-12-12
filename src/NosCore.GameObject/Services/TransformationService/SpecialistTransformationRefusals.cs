//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.TransformationService;

public static class SpecialistTransformationRefusals
{
    // The line the player sees when a toggle did not go through, or null when it did.
    public static MsgiPacket? Refusal(this SpecialistTransformationResult result) => result switch
    {
        SpecialistOnCooldown(var secondsLeft) => new MsgiPacket
        {
            Type = MessageType.Default,
            Message = Game18NConstString.CantTrasformWithSideEffect,
            ArgumentType = 4,
            Game18NArguments = { secondsLeft }
        },
        SpecialistTransformationOutcome.NoSpecialistCardEquipped => Refusal(Game18NConstString.NoSpecialistCardEquipped),
        SpecialistTransformationOutcome.InVehicle => Refusal(Game18NConstString.CantUseInVehicle),
        SpecialistTransformationOutcome.NoPoints => Refusal(Game18NConstString.ZeroPointsTransformationCancelled),
        SpecialistTransformationOutcome.SkillsCoolingDown => Refusal(Game18NConstString.CanTransformWithCooldownComplete),
        _ => null,
    };

    private static MsgiPacket Refusal(Game18NConstString message) =>
        new() { Type = MessageType.Default, Message = message };
}
