//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.ShellService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.ShellOptionService;

public sealed class ChampionOptionService(IChampionShellService championShells, IRandomProvider random) : IChampionOptionService
{
    public void RollFor(WearableInstance gear)
    {
        if (!gear.Item.IsHeroic || gear.Item.ItemType is not (ItemType.Weapon or ItemType.Armor) || gear.Item.IsPartnerGear()
            || gear.Rare is < 1 or > byte.MaxValue)
        {
            return;
        }

        var isWeapon = IsWeapon(gear);
        var kind = Pick(Enum.GetValues<ShellType>(), type => championShells.GetKindWeight(type, isWeapon));
        var rolled = new List<EquipmentOptionDto>();
        foreach (var slot in championShells.GetSlots(kind, (byte)gear.Rare, isWeapon).Where(s => random.RollsPercent(s.Chance)))
        {
            var pool = Pool(isWeapon, slot.Level).Where(o => rolled.All(r => r.Type != o.Type)).ToList();
            if (pool.Count == 0)
            {
                continue;
            }

            var option = Pick(pool, o => o.Weight);
            rolled.Add(new EquipmentOptionDto
            {
                Id = Guid.NewGuid(),
                WearableInstanceId = gear.Id,
                Level = slot.Level,
                Type = option.Type,
                Value = RollValue(option),
            });
        }

        gear.ChangeOptions(rolled);
        gear.ShellRarity = null;
        gear.AppliedShellLevel = null;
        gear.ResetShellUpgrades();
    }

    public IReadOnlyList<EquipmentOptionDto> Reroll(WearableInstance gear) =>
        EquipmentOptions.Of(gear).Select(option =>
        {
            var rolled = option.CopyFor(gear.Id);
            rolled.Value = Pool(IsWeapon(gear), option.Level)
                .Where(o => o.Type == option.Type)
                .Select(RollValue)
                .DefaultIfEmpty(option.Value)
                .First();
            return rolled;
        }).ToList();

    private static bool IsWeapon(WearableInstance gear) => gear.Item.ItemType == ItemType.Weapon;

    private int RollValue(ChampionShellOption<byte> option) => random.Next(option.Minimum, option.Maximum + 1);

    private T Pick<T>(IReadOnlyCollection<T> from, Func<T, int> weight)
    {
        var roll = random.Next(0, from.Sum(weight));
        return from.First(candidate => (roll -= weight(candidate)) < 0);
    }

    private IEnumerable<ChampionShellOption<byte>> Pool(bool isWeapon, byte level) => isWeapon
        ? championShells.GetWeaponOptions(level).Select(o => new ChampionShellOption<byte>((byte)o.Type, o.Minimum, o.Maximum, o.Weight))
        : championShells.GetArmorOptions(level).Select(o => new ChampionShellOption<byte>((byte)o.Type, o.Minimum, o.Maximum, o.Weight));
}
