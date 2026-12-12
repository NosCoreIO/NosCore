//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

namespace NosCore.Data.CommandPackets
{
    public interface ICharacterCommandPacket
    {
        string? Name { get; }
    }

    public interface ITimedPenaltyPacket : ICharacterCommandPacket
    {
        int Minutes { get; }

        string? Reason { get; }
    }
}
