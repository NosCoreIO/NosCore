//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.ShellUpgradeService;
using NosCore.Data.Dto;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.ShellUpgradeOptionService;

public sealed class ShellUpgradeOptionService(IShellUpgradeService shellUpgradeService) : IShellUpgradeOptionService, ISingletonService
{
    private const short LevelsPerMaxLevel = 10;

    public IReadOnlyCollection<EquipmentOptionDto> GetRaisedOptions(WearableInstance piece) =>
        piece.ShellUpgrades is { Count: > 0 }
            ? EquipmentOptions.Of(piece).Select(o => Raise(piece, o)).ToList()
            : EquipmentOptions.Of(piece);

    public List<EInfoShellOptionSubPacket> Describe(WearableInstance piece) => EquipmentOptions.Of(piece)
        .OrderBy(o => o.Level)
        .Select(o => new EInfoShellOptionSubPacket
        {
            Level = o.Level, Type = o.Type, Value = o.Value, UpgradeCount = ShownCount(piece, o), IsArmor = IsArmor(piece)
        })
        .ToList();

    public byte GetMaxLevel(WearableInstance gear) =>
        gear.Item.IsHeroic && EquipmentOptions.Of(gear) is { Count: > 0 } options
            ? shellUpgradeService.GetMaxLevel(options.Max(o => shellUpgradeService.GetGrade(o.Level)))
            : (byte)0;

    public short GetShownLevel(WearableInstance gear)
    {
        var level = (short)(GetMaxLevel(gear) * LevelsPerMaxLevel + gear.ShellLevel());
        return gear.IsShellDissolved ? (short)-level : level;
    }

    public IReadOnlyList<(EquipmentOptionDto Option, double Share)> GetOpenOptions(WearableInstance gear) =>
        EquipmentOptions.Of(gear)
            .GroupBy(o => shellUpgradeService.GetGrade(o.Level))
            .SelectMany(grade =>
            {
                var weight = shellUpgradeService.GetGradeWeight(gear.ShellLevel(), grade.Key);
                // Once an option of a grade was raised, the others of that grade stay as they are.
                var raised = grade.Where(o => gear.ShellUpgradesOf(o) > 0).ToList();
                var open = (raised.Count > 0 ? raised : grade.ToList())
                    .Where(o => weight > 0 && gear.ShellUpgradesOf(o) < shellUpgradeService.MaxOptionBonus)
                    .ToList();
                return open.Select(o => (o, weight / open.Count));
            })
            .ToList();

    public SuSucPacket GenerateSuSuc(WearableInstance gear, OptionWindowState state = OptionWindowState.Current)
    {
        var options = Describe(gear);
        return new SuSucPacket
        {
            State = state,
            IsArmor = IsArmor(gear),
            Level = gear.ShellLevel(),
            OptionCount = (byte)options.Count,
            Options = options,
            SuccessShare = gear.ShellLevel() < GetMaxLevel(gear) ? (byte)Math.Round(GetOpenOptions(gear).Sum(o => o.Share)) : (byte)0,
        };
    }

    public ZiSucPacket GenerateZiSuc(WearableInstance gear, OptionWindowState state = OptionWindowState.Current)
    {
        var options = Describe(gear);
        return new ZiSucPacket
        {
            State = state,
            IsArmor = IsArmor(gear),
            Level = gear.ShellLevel(),
            OptionCount = (byte)options.Count,
            Options = options.Count > 0 ? options : null,
        };
    }

    public ScComplPacket GenerateScCompl(WearableInstance gear, EquipmentOptionDto option, Game18NConstString message) => new()
    {
        OptionLevel = option.Level,
        OptionType = option.Type,
        OptionValue = option.Value,
        UpgradeCount = ShownCount(gear, option),
        IsArmor = IsArmor(gear),
        Message = message,
        ItemVNum = gear.ItemVNum,
        Level = gear.ShellLevel(),
    };

    // The client puts brackets around the option raised last.
    private static short ShownCount(WearableInstance piece, EquipmentOptionDto option)
    {
        var count = piece.ShellUpgradesOf(option);
        return (short)(piece.ShellUpgrades?.LastOrDefault() == option.Type ? -count : count);
    }

    private EquipmentOptionDto Raise(WearableInstance piece, EquipmentOptionDto option)
    {
        var raised = option.CopyFor(piece.Id);
        raised.Value += piece.ShellUpgradesOf(option) * (IsArmor(piece)
            ? shellUpgradeService.GetGain((ArmorShellOptionType)option.Type)
            : shellUpgradeService.GetGain((WeaponShellOptionType)option.Type));
        return raised;
    }

    private static bool IsArmor(WearableInstance piece) => piece.Item.EquipmentSlot == EquipmentType.Armor;
}
