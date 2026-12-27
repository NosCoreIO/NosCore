//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Handlers.Guri;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

public sealed class PetNameTag() : TeacherItem(TeacherItemEffectType.PetNameTag, MateType.Pet)
{
    // The tag is used up once the client sends the name back.
    public override async Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item)
    {
        await owner.SendPacketAsync(new GuriPacket
        {
            Type = GuriPacketType.TextInput,
            Argument = PetNameHandler.TextInputArgument,
            SecondArgument = 1,
            EntityId = mate.MateTransportId
        });
        return false;
    }
}
