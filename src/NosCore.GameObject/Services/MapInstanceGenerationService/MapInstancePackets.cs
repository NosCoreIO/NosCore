//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.MapInstanceGenerationService
{
    public static class MapInstancePackets
    {
        public static List<IPacket> GetMapItems(this MapInstance map, RegionType language)
        {
            var packets = new List<IPacket>();
            map.Portals.ForEach(s => packets.Add(s.GenerateGp()));
            packets.AddRange(map.Buttons.Values.Select(button => button.GenerateIn()));

            foreach (var s in map.EnumerateMonsters())
            {
                if (!s.IsAlive)
                {
                    continue;
                }

                packets.Add(s.GenerateIn(SpawnEffectType.NoEffect));
                packets.AddRange(s.GenerateMarks(map.EcsWorld.Now));

                if (s.Size != 10)
                {
                    packets.Add(s.GenerateCharSc());
                }
            }

            foreach (var s in map.EnumerateNpcs())
            {
                if (!s.IsAlive)
                {
                    continue;
                }

                packets.Add(s.GenerateIn());
                packets.AddRange(s.GenerateMarks(map.EcsWorld.Now));

                if (s.Shop != null)
                {
                    var shopPacket = s.GenerateShop(language);
                    packets.Add(shopPacket);
                }

                if (s.Size != 10)
                {
                    packets.Add(s.GenerateCharSc());
                }
            }

            foreach (var mapItem in map.GetMapItemBundles())
            {
                packets.Add(mapItem.GenerateIn());
            }
            return packets;
        }

        // The client lists the placed objects next to a visitor from this table; the owner fills it from mlobjlst.
        public static MltobjPacket GenerateMltobj(this MapInstance map)
        {
            return new MltobjPacket
            {
                MltobjSubPacket = map.MapDesignObjects.Values
                    .OrderBy(o => o.Slot)
                    .Select(o => (MltobjSubPacket?)new MltobjSubPacket
                    {
                        VNum = o.InventoryItemInstance?.ItemInstance.ItemVNum ?? 0,
                        Slot = o.Slot,
                        MapX = o.MapX,
                        MapY = o.MapY
                    })
                    .ToList()
            };
        }

        public static CMapPacket GenerateCMap(this MapInstance map, bool enter)
        {
            return new CMapPacket
            {
                Type = 0,
                Id = map.ShownMapId ?? map.Map.MapId,
                IsEntering = enter
            };
        }
    }
}
