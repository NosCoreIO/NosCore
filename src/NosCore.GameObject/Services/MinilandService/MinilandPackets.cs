//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations;
using NosCore.GameObject.Ecs;
using NosCore.Packets.ServerPackets.Miniland;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.MinilandService;

public static class MinilandPackets
{
    public static MlobjlstPacket GenerateMlobjlst(this PlayerComponentBundle player,
        IReadOnlyDictionary<Guid, MapDesignObject> installed)
    {
        var mlobj = new List<MlobjlstSubPacket?>();
        foreach (var item in player.Inventory.Where(s => s.Value.Type == NoscorePocketType.Miniland)
            .OrderBy(s => s.Value.Slot).Select(s => s.Value))
        {
            var used = installed.TryGetValue(item.Id, out var mp);

            mlobj.Add(new MlobjlstSubPacket
            {
                InUse = used,
                Slot = item.Slot,
                MlObjSubPacket = new MlobjSubPacket
                {
                    MapX = mp?.MapX ?? 0,
                    MapY = mp?.MapY ?? 0,
                    Width = item.ItemInstance.Item.Width,
                    Height = item.ItemInstance.Item.Height,
                    DurabilityPoint = used ? item.ItemInstance.DurabilityPoint : 0,
                    Unknown = 100,
                    IsSwitchedOn = false,
                    IsInUse = item.ItemInstance.Item.IsWarehouse
                }
            });
        }

        return new MlobjlstPacket
        {
            MlobjlstSubPacket = mlobj
        };
    }
}
