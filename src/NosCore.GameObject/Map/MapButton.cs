//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Map
{
    // The client draws a button as a map object and asks for it with `get`, so its id stays below
    // the first dropped item's.
    public class MapButton
    {
        public const int LastId = 99999;

        public int MapButtonId { get; init; }

        public short PositionX { get; init; }

        public short PositionY { get; init; }

        public short OffVNum { get; init; }

        public short OnVNum { get; init; }

        public bool Toggles { get; init; }

        // Each pull after the first only closes or reopens the doors the first one opened.
        public bool TurnsBack { get; init; }

        public ButtonKind Kind { get; init; }

        public bool IsOn { get; set; }

        // A key is taken with the bar a box is opened with.
        public DelayPacketType BarType => Kind == ButtonKind.Key ? DelayPacketType.OpeningBox : DelayPacketType.Button;

        public int TimesSwitchedOn { get; set; }

        public bool CanBeUsed => !IsOn || Toggles || TurnsBack;

        // The rooms each door this button opened leads from and to.
        public HashSet<(int From, int To)> OpenedDoors { get; } = [];

        public InPacket GenerateIn()
        {
            return new InPacket
            {
                VisualType = VisualType.Object,
                VisualId = MapButtonId,
                VNum = (IsOn ? OnVNum : OffVNum).ToString(),
                PositionX = PositionX,
                PositionY = PositionY,
                InItemSubPacket = new InItemSubPacket
                {
                    Amount = 1
                }
            };
        }

        public OutPacket GenerateOut()
        {
            return new OutPacket
            {
                VisualType = VisualType.Object,
                VisualId = MapButtonId
            };
        }
    }
}
