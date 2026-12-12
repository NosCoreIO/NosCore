//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using Riok.Mapperly.Abstractions;

namespace NosCore.PacketHandlers.Mapping;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Source, UseDeepCloning = true)]
public static partial class PacketMapper
{
    // A new packet, not the job packet seen as its base: the session picks the handler by runtime type.
    // The class a job packet asks for is decided by its handler, which sets TargetClass.
    [MapperIgnoreSource(nameof(CharNewJobPacket.JobClass))]
    [MapperIgnoreSource(nameof(CharNewJobPacket.ValidationResult))]
    [MapperIgnoreSource(nameof(CharNewJobPacket.IsValid))]
    [MapperIgnoreTarget(nameof(CharNewPacket.ValidationResult))]
    public static partial CharNewPacket ToCharNewPacket(CharNewJobPacket packet);
}
