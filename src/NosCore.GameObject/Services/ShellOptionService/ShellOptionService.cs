//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.ShellService;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.ShellOptionService;

public sealed class ShellOptionService(
    IShellService shellService,
    IRandomProvider random,
    IDao<EquipmentOptionDto, Guid> equipmentOptionDao) : IShellOptionService
{
    private const byte WeaponShell = 0;

    private async Task<IReadOnlyList<EquipmentOptionDto>> LoadAsync(Guid wearableInstanceId) =>
        await equipmentOptionDao.Where(o => o.WearableInstanceId == wearableInstanceId).OrderBy(o => o.Level).ToListAsync();

    public async Task AttachAsync(IEnumerable<IItemInstance?> items)
    {
        var wearables = items.OfType<IItemWithOptions>().Where(w => w.EquipmentOptions == null).ToList();
        if (wearables.Count == 0)
        {
            return;
        }

        var ids = wearables.Select(w => w.Id).ToHashSet();
        var options = (await MapExecutor.StepAwayAsync(() => equipmentOptionDao.Where(o => ids.Contains(o.WearableInstanceId)).ToListAsync()))
            .ToLookup(o => o.WearableInstanceId);
        foreach (var wearable in wearables)
        {
            wearable.EquipmentOptions = options[wearable.Id].OrderBy(o => o.Level).ToList();
        }
    }

    public async Task StoreChangedAsync(IEnumerable<IItemInstance> items)
    {
        foreach (var piece in items.OfType<IItemWithOptions>().Where(p => p.HasChangedOptions))
        {
            var options = piece.EquipmentOptions ?? [];
            var kept = options.Select(o => o.Id).ToHashSet();
            var dropped = (await LoadAsync(piece.Id)).Select(o => o.Id).Where(id => !kept.Contains(id)).ToList();
            if (dropped.Count > 0)
            {
                await equipmentOptionDao.TryDeleteAsync(dropped).OrFailAsync("EquipmentOption delete");
            }

            if (options.Count > 0)
            {
                await equipmentOptionDao.TryInsertOrUpdateAsync(options).OrFailAsync("EquipmentOption upsert");
            }
        }
    }

    public IReadOnlyList<EquipmentOptionDto> Roll(WearableInstance shell)
    {
        if (shell.Item.ShellType is not { } type || shell.Rare is < 1 or > byte.MaxValue)
        {
            return [];
        }

        var rolled = new List<EquipmentOptionDto>();
        foreach (var slot in shellService.GetSlots(type, (byte)shell.Rare))
        {
            if (!slot.Guaranteed && random.NextDouble() >= 0.5)
            {
                continue;
            }

            var pool = Pool(shell.Item.ItemSubType == WeaponShell, slot.Level)
                .Where(o => rolled.All(r => r.Type != o.Type))
                .ToList();
            if (pool.Count == 0)
            {
                continue;
            }

            var (optionType, minimum, maximum) = pool[Pick(pool.Count)];
            rolled.Add(new EquipmentOptionDto
            {
                Id = Guid.NewGuid(),
                WearableInstanceId = shell.Id,
                Level = slot.Level,
                Type = optionType,
                Value = RollValue(minimum, maximum, shell.Upgrade),
            });
        }

        return rolled;
    }

    public IReadOnlyList<EquipmentOptionDto> Reroll(WearableInstance gear, byte shellLevel) =>
        EquipmentOptions.Of(gear).Select(option =>
        {
            var rolled = option.CopyFor(gear.Id);
            rolled.Value = Pool(gear.Item.ItemType == ItemType.Weapon, option.Level)
                .Where(o => o.Type == option.Type)
                .Select(o => RollValue(o.Minimum, o.Maximum, shellLevel))
                .DefaultIfEmpty(option.Value)
                .First();
            return rolled;
        }).ToList();

    public async Task<bool> CopyAsync(Guid fromWearableInstanceId, IItemWithOptions copy)
    {
        var from = copy.HasChangedOptions ? copy.EquipmentOptions ?? [] : await LoadAsync(fromWearableInstanceId);
        var options = from.Select(o => o.CopyFor(copy.Id)).ToList();
        if (options.Count > 0 && !await equipmentOptionDao.TryInsertOrUpdateAsync(options))
        {
            return false;
        }

        copy.EquipmentOptions = options;
        copy.HasChangedOptions = false;
        return true;
    }

    private IEnumerable<(byte Type, int Minimum, int Maximum)> Pool(bool weapon, byte level) => weapon
        ? shellService.GetWeaponOptions(level).Select(o => ((byte)o.Type, o.Minimum, o.Maximum))
        : shellService.GetArmorOptions(level).Select(o => ((byte)o.Type, o.Minimum, o.Maximum));

    private int RollValue(int minimum, int maximum, byte shellLevel) =>
        shellService.GetValue(minimum + Pick(maximum - minimum + 1), shellLevel);

    private int Pick(int count) => Math.Min((int)(random.NextDouble() * count), count - 1);
}
