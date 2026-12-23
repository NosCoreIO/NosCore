//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;

namespace NosCore.GameObject.Services.FairyOptionService;

public static class FairyPackets
{
    public static PaSucPacket GeneratePaSuc(this WearableInstance fairy)
    {
        var options = fairy.OptionsNewestFirst()
            .Select(o => new FairyRollOptionSubPacket { Level = o.Level, IsLocked = o.IsLocked, Type = o.Type, Value = o.Value })
            .ToList();
        return new PaSucPacket { State = OptionWindowState.Current, OptionCount = (byte)options.Count, Options = options };
    }

    public static PaSucPacket GenerateRolledPaSuc(this WearableInstance fairy)
    {
        var before = (fairy.EquipmentOptions ?? []).ToDictionary(o => o.Position, o => o.Value);
        var options = (fairy.RolledOptions ?? []).OrderByDescending(o => o.Position)
            .Select(o => new FairyRollOptionSubPacket
            {
                Level = o.Level,
                IsLocked = o.IsLocked,
                Type = o.Type,
                Value = o.Value,
                Trend = o.Value.CompareTo(before.GetValueOrDefault(o.Position)) switch
                {
                    > 0 => OptionTrend.Higher,
                    < 0 => OptionTrend.Lower,
                    _ => OptionTrend.Unchanged,
                },
            })
            .ToList();
        return new PaSucPacket { State = OptionWindowState.Result, OptionCount = (byte)options.Count, Options = options };
    }

    public static List<EInfoFairyOptionSubPacket> GenerateFairyOptions(this IItemWithOptions fairy) =>
        fairy.OptionsNewestFirst()
            .Select(o => new EInfoFairyOptionSubPacket { Level = o.Level, IsLocked = o.IsLocked, Type = o.Type, Value = o.Value })
            .ToList();

    public static PaComplPacket GeneratePaCompl(this WearableInstance fairy, EquipmentOptionDto option, Game18NConstString message) => new()
    {
        OptionLevel = option.Level,
        OptionType = option.Type,
        OptionValue = option.Value,
        Message = message,
        ItemVNum = fairy.ItemVNum,
        Level = fairy.Upgrade,
    };
}
