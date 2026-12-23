//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;

namespace NosCore.GameObject.Services.ShellUpgradeOptionService;

public interface IShellUpgradeOptionService
{
    // The options of a piece with what its shell upgrades add to them.
    IReadOnlyCollection<EquipmentOptionDto> GetRaisedOptions(WearableInstance piece);

    // The options as the client lists them: it adds up the upgrades itself.
    List<EInfoShellOptionSubPacket> Describe(WearableInstance piece);

    byte GetMaxLevel(WearableInstance gear);

    // The highest level and the level in one number, turned negative by a solvent.
    short GetShownLevel(WearableInstance gear);

    // The options the next upgrade can raise, with the share of the success rate each holds.
    IReadOnlyList<(EquipmentOptionDto Option, double Share)> GetOpenOptions(WearableInstance gear);

    SuSucPacket GenerateSuSuc(WearableInstance gear, OptionWindowState state = OptionWindowState.Current);

    ZiSucPacket GenerateZiSuc(WearableInstance gear, OptionWindowState state = OptionWindowState.Current);

    ScComplPacket GenerateScCompl(WearableInstance gear, EquipmentOptionDto option, Game18NConstString message);
}
