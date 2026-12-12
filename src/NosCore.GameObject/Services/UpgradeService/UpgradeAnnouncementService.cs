//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.ItemInfoService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.UpgradeService;

public sealed class UpgradeAnnouncementService(ISessionRegistry sessionRegistry, IItemInfoService itemInfoService)
    : IUpgradeAnnouncementService, ISingletonService
{
    // The client reads the player's name, the item, then the level.
    private const byte NameItemLevel = 15;

    // A speaker line that shows only the item, not a message.
    private const byte ItemOnlyOratorSlot = 16;

    private const byte UpgradedItemLine = 4;

    public async Task AnnounceAsync(ClientSession session, IItemInstance item, byte upgrade)
    {
        var character = session.Character;
        await sessionRegistry.BroadcastPacketAsync(new Msgi2Packet
        {
            Type = MessageType.DefaultAndNotification,
            Message = Game18NConstString.PetUpgradedSkill,
            ArgumentType = NameItemLevel,
            Game18NArguments = { character.Name, item.ItemVNum, upgrade },
        });
        await sessionRegistry.BroadcastPacketAsync(new SayItemtPacket
        {
            VisualType = VisualType.Player,
            VisualId = character.VisualId,
            OratorSlot = ItemOnlyOratorSlot,
            Type = UpgradedItemLine,
            ItemVNum = item.ItemVNum,
            VisualName = character.Name,
            ItemInfo = itemInfoService.GenerateInfo(item),
        });
    }
}
