//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using System.Collections.Generic;
using System.Linq;

namespace NosCore.GameObject.Services.MateService;

public static class MatePackets
{
    public static IEnumerable<IPacket> GenerateMateRoster(this PlayerComponentBundle player,
        IPartnerSkillCatalog partnerSkills) =>
        new IPacket[] { new PclearPacket() }
            .Concat(player.GenerateMateSheets(partnerSkills));

    public static IPacket GenerateSheet(this Mate mate, Inventory inventory, IPartnerSkillCatalog partnerSkills) =>
        mate.MateType == MateType.Pet ? mate.GenerateScp() : mate.GenerateScn(inventory, partnerSkills);

    // What the client's pet and partner windows show, without emptying the party panel first.
    public static IEnumerable<IPacket> GenerateMateSheets(this PlayerComponentBundle player,
        IPartnerSkillCatalog partnerSkills) =>
        MateService.GenerateScPackets(player.Mates.Values, player.Inventory, partnerSkills);
}
