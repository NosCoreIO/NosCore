//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    [UsedImplicitly]
    public sealed class GetSavingsBookHandler(IItemGenerationService itemProvider, IItemCatalog itemCatalog,
        IItemDeliveryService itemDelivery) : INrunEventHandler
    {
        public bool Handles(NrunRunnerType runner) => runner == NrunRunnerType.GetSavingsBook;

        public NrunOrigin Origin => NrunOrigin.DialogLine;

        public async Task HandleAsync(ClientSession session, IAliveEntity? target, NrunPacket packet)
        {
            var character = session.Character;
            if (target is not NpcComponentBundle
                || itemCatalog.GetItemWithEffect(ItemEffectType.CuarryBankSavingsBook) is not { } savingsBook)
            {
                return;
            }

            if (character.Inventory.Values.Any(i => i.ItemInstance.ItemVNum == savingsBook.VNum))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.YouHaveAlreadyReceivedIt));
                return;
            }

            await itemDelivery.DeliverAsync(character, itemProvider.Create(savingsBook.VNum, 1), ItemOverflow.Refuse);
        }
    }
}
