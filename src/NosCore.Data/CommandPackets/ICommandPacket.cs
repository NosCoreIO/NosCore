//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using JetBrains.Annotations;
using NosCore.Packets;
using NosCore.Packets.Interfaces;

namespace NosCore.Data.CommandPackets
{
    public interface ICommandPacket : IPacket
    {
        [UsedImplicitly]
        string Help();
    }

    public abstract class CommandPacket : PacketBase, ICommandPacket, IValidatableObject
    {
        // How many arguments were typed. An argument left out reads as its default, which for some commands is a value of its own.
        public int? TypedArguments { get; set; }

        protected virtual int RequiredArguments => 0;

        public abstract string Help();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
            TypedArguments < RequiredArguments ? [new ValidationResult(Help(), [nameof(TypedArguments)])] : [];
    }
}
