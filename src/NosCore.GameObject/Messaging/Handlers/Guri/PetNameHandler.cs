//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.GroupService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    [UsedImplicitly]
    [OnGuri(GuriPacketType.TextInputReply)]
    public sealed class PetNameHandler(IInventoryService inventoryService, IPartnerSkillCatalog partnerSkillCatalog)
    {
        // The window the name tag opens, which the client's reply repeats.
        public const uint TextInputArgument = 1;

        [UsedImplicitly]
        public async Task Handle(GuriPacketReceivedEvent evt)
        {
            var packet = evt.Packet;
            if (packet.Argument != TextInputArgument
                || string.IsNullOrWhiteSpace(packet.Value) || packet.Data is not { } transportId)
            {
                return;
            }

            var owner = evt.ClientSession.Character;
            if (!owner.Mates.TryGetValue(transportId, out var mate) || mate.MateType != MateType.Pet)
            {
                return;
            }

            var tag = owner.Inventory.Values.FirstOrDefault(i => i.Type == NoscorePocketType.Etc
                && i.ItemInstance.Item.ItemType == ItemType.Teacher
                && i.ItemInstance.Item.Effect == (ItemEffectType)TeacherItemEffectType.PetNameTag);
            if (tag == null)
            {
                return;
            }

            mate.Name = packet.Value.CutTo(StringExtensions.ColumnLength);
            await owner.UseUpOneAsync(inventoryService, tag);
            if (mate.Entity is { } entity)
            {
                await owner.MapInstance.SendPacketAsync(entity.GenerateOut());
                await mate.ShowAsync(owner, owner.MapInstance, partnerSkillCatalog);
            }

            await owner.SendPacketAsync(mate.GenerateScp());
            await owner.SendPartyPanelAsync();
            await owner.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NewNameAssignedToCompanion));
        }
    }
}
