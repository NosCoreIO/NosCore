//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.Miniland;
using System;
using System.Linq;

namespace NosCore.GameObject.Services.MinilandService
{
    public class MapDesignObject : MinilandObjectDto
    {
        public short Effect { get; set; }

        public byte Width { get; set; }

        public byte Height { get; set; }

        public short Slot { get; set; }

        public short DurabilityPoint => (short)(InventoryItemInstance?.ItemInstance?.DurabilityPoint ?? 0);

        public bool IsWarehouse { get; set; }

        public InventoryItemInstance? InventoryItemInstance { get; set; }

        public const byte HighestBoxTier = 4;

        public byte BoxAmount(int tier) => tier switch
        {
            0 => Level1BoxAmount,
            1 => Level2BoxAmount,
            2 => Level3BoxAmount,
            3 => Level4BoxAmount,
            _ => Level5BoxAmount
        };

        public void SetBoxAmount(int tier, byte amount)
        {
            switch (tier)
            {
                case 0:
                    Level1BoxAmount = amount;
                    break;
                case 1:
                    Level2BoxAmount = amount;
                    break;
                case 2:
                    Level3BoxAmount = amount;
                    break;
                case 3:
                    Level4BoxAmount = amount;
                    break;
                default:
                    Level5BoxAmount = amount;
                    break;
            }
        }

        public bool HasFullBox => Enumerable.Range(0, HighestBoxTier + 1).Any(tier => BoxAmount(tier) == byte.MaxValue);

        // The count is stored in a byte: a full stack keeps its boxes instead of wrapping to none.
        public void AddBox(int tier)
        {
            var amount = BoxAmount(tier);
            if (amount < byte.MaxValue)
            {
                SetBoxAmount(tier, (byte)(amount + 1));
            }
        }

        public GroundEffectPacket GenerateEffect()
        {
            return GenerateEffect(false);
        }

        public GroundEffectPacket GenerateEffect(bool isRemoval)
        {
            return new GroundEffectPacket
            {
                Effect = (ushort)Effect,
                XYCoordinates = $"{MapX}{MapY:00}",
                MapX = (ushort)MapX,
                MapY = (ushort)MapY,
                IsRemoval = isRemoval
            };
        }

        public MlobjPacket GenerateMapDesignObject()
        {
            return GenerateMapDesignObject(false);
        }

        public MlobjPacket GenerateMapDesignObject(bool isRemoval)
        {
            return new MlobjPacket
            {
                InUse = !isRemoval,
                Slot = Slot,
                MlobjSubPacket = new MlobjSubPacket
                {
                    MapX = MapX,
                    MapY = MapY,
                    Width = Math.Max(Width, (byte)1),
                    Height = Math.Max(Height, (byte)1),
                    DurabilityPoint = DurabilityPoint,
                    IsSwitchedOn = false,
                    IsInUse = IsWarehouse
                }
            };
        }
    }
}
