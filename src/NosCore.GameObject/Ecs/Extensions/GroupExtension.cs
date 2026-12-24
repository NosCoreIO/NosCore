//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Ecs.Extensions
{
    public static class GroupExtension
    {
        public static PidxPacket GeneratePidx(this Group group, PlayerComponentBundle player)
        {
            return new PidxPacket
            {
                GroupId = group.Count == 1 ? null : group.GroupId,
                SubPackets = group.Count == 1 ? new List<PidxSubPacket?> { player.GenerateSubPidx() }
                    : group.MembersInJoiningOrder.Select(s => s.GenerateSubPidx()).ToList() as List<PidxSubPacket?>
            };
        }

        // A player without a party stands for themselves wherever they are; a party counts only the
        // members on the given map.
        public static List<PlayerComponentBundle> PartyOn(this PlayerComponentBundle player, MapWorld world)
        {
            if (player.Group.Count <= 1)
            {
                return [player];
            }

            return player.Group.MembersInJoiningOrder
                .Where(s => s.World == world && s.World.IsAlive(s.Entity))
                .ToList();
        }

        // The players on the map who fought, themselves or through a pet or partner, and their parties' members there.
        public static List<PlayerComponentBundle> PartiesOf(this MapWorld world, IEnumerable<Entity> fighters)
        {
            var players = new List<PlayerComponentBundle>();
            foreach (var handle in fighters.Where(world.IsAlive))
            {
                PlayerComponentBundle? fighter = world.TryGetComponent<EntityIdentityComponent>(handle) switch
                {
                    { VisualType: VisualType.Player } => new PlayerComponentBundle(handle, world),
                    { VisualType: VisualType.Npc } when world.HasComponent<MateStateComponent>(handle) =>
                        new MateComponentBundle(handle, world).OwnerOnMap(),
                    _ => null,
                };
                if (fighter is { } player)
                {
                    players.AddRange(player.PartyOn(world).Prepend(player));
                }
            }

            return players.DistinctBy(player => player.CharacterId).ToList();
        }
    }
}
