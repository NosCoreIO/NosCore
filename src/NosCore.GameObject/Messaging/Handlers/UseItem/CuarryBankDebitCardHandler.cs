//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.Algorithm.BankService;
using NosCore.GameObject.Services.BankService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    [UsedImplicitly]
    [OnItemEffect(ItemEffectType.CuarryBankDebitCard)]
    public sealed class CuarryBankDebitCardHandler(IInventoryService inventoryService, IBankService bankService, INpcDialogService npcDialogService)
    {
        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var session = evt.ClientSession;
            var character = session.Character;
            if (!character.IsAlive)
            {
                return;
            }

            if (!character.MapInstance.Kind.IsOpenWorld)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CanNotBeUsedHere));
                return;
            }

            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            npcDialogService.OpenRemotely(character, NpcDialogWindow.Bank);
            await session.SendPacketAsync(character.GenerateGb(BankActionType.OpenBank, bankService));
        }
    }
}
