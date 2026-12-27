//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ImprovementRules;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.UseItem
{
    // A shell dropped on a weapon or armour copies its options onto it and binds it.
    [UsedImplicitly]
    [OnItemType(ItemType.Shell)]
    public sealed class ShellHandler(IInventoryService inventoryService, IRandomProvider random,
        IBattleStatsProvider battleStatsProvider)
    {
        private const byte WeaponShell = 0;
        private const double ReplaceChance = 0.5;

        [UsedImplicitly]
        public async Task Handle(ItemUsedEvent evt)
        {
            var packet = evt.Packet;
            if (evt.InventoryItem.ItemInstance is not WearableInstance { Item.ItemType: ItemType.Shell } shell
                || packet.TargetType is not { } targetType || packet.TargetSlot is not { } targetSlot)
            {
                return;
            }

            var session = evt.ClientSession;
            var character = session.Character;
            if (character.Inventory.LoadBySlotAndType(targetSlot, targetType.ToNoscorePocketType())?.ItemInstance
                is not WearableInstance equipment || equipment.Id == shell.Id)
            {
                return;
            }

            var shellOptions = shell.EquipmentOptions ?? [];
            if (shellOptions.Count == 0)
            {
                await evt.SendMessageAsync(Game18NConstString.CantInsertUnidentifiedShells);
                return;
            }

            if (equipment.Item.ItemType != (shell.Item.ItemSubType == WeaponShell ? ItemType.Weapon : ItemType.Armor))
            {
                await evt.SendMessageAsync(Game18NConstString.IncorrectEquipmentAndOptionType);
                return;
            }

            if (await evt.RefusesAsync(Improvement.ApplyShell, equipment))
            {
                return;
            }

            if (equipment.Rare < shell.Rare)
            {
                await evt.SendMessageAsync(Game18NConstString.ItemRarityTooLow);
                return;
            }

            if (equipment.Item.LevelMinimum < shell.Upgrade)
            {
                await evt.SendMessageAsync(Game18NConstString.NoItemInsertionLevelTooLow);
                return;
            }

            var replacing = equipment.EquipmentOptions is { Count: > 0 };
            if (packet.Mode == 0)
            {
                await session.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = new UseItemPacket
                    {
                        VisualType = packet.VisualType,
                        VisualId = character.CharacterId,
                        Type = packet.Type,
                        Slot = packet.Slot,
                        Mode = 1,
                        Parameter = packet.Parameter,
                        TargetType = targetType,
                        TargetSlot = targetSlot
                    },
                    Question = replacing ? Game18NConstString.ExistingOptionsWillBeRemoved : Game18NConstString.AskAddOptions
                });
                return;
            }

            if (replacing && random.NextDouble() >= ReplaceChance)
            {
                await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
                await evt.SendMessageAsync(Game18NConstString.ShellBroken);
                return;
            }

            equipment.ChangeOptions(shellOptions.Select(o => o.CopyFor(equipment.Id)));
            await character.UseUpOneAsync(inventoryService, evt.InventoryItem);
            equipment.BoundCharacterId = character.CharacterId;
            equipment.ShellRarity = (byte)shell.Rare;
            equipment.AppliedShellLevel = shell.Upgrade;
            equipment.ResetShellUpgrades();
            await evt.SendMessageAsync(replacing ? Game18NConstString.OptionChanged : Game18NConstString.OptionHasBeenAdded);
            if (targetType.ToNoscorePocketType() == NoscorePocketType.Wear)
            {
                await session.SendPacketAsync(character.GenerateSc(battleStatsProvider));
            }
        }
    }
}
