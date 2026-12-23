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
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Services.ShellOptionService;

public sealed class ShellOptionService(
    IShellService shellService,
    IRandomProvider random,
    IDao<EquipmentOptionDto, Guid> equipmentOptionDao) : IShellOptionService
{
    private const byte WeaponShell = 0;

    public async Task<IReadOnlyList<EquipmentOptionDto>> LoadAsync(Guid wearableInstanceId) =>
        await equipmentOptionDao.Where(o => o.WearableInstanceId == wearableInstanceId).OrderBy(o => o.Level).ToListAsync();

    public async Task AttachAsync(IEnumerable<IItemInstance?> items)
    {
        var wearables = items.OfType<IItemWithOptions>().Where(w => w.EquipmentOptions == null).ToList();
        if (wearables.Count == 0)
        {
            return;
        }

        var ids = wearables.Select(w => w.Id).ToHashSet();
        var options = (await equipmentOptionDao.Where(o => ids.Contains(o.WearableInstanceId)).ToListAsync())
            .ToLookup(o => o.WearableInstanceId);
        foreach (var wearable in wearables)
        {
            wearable.EquipmentOptions = options[wearable.Id].OrderBy(o => o.Level).ToList();
        }
    }

    public async Task ReloadAsync(IItemWithOptions piece)
    {
        piece.EquipmentOptions = (await LoadAsync(piece.Id)).ToList();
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
                Value = shellService.GetValue(minimum + Pick(maximum - minimum + 1), shell.Upgrade),
            });
        }

        return rolled;
    }

    public async Task SaveAsync(Guid wearableInstanceId, IEnumerable<EquipmentOptionDto> options)
    {
        await equipmentOptionDao.TryInsertOrUpdateAsync(options.Select(o => o.CopyFor(wearableInstanceId)).ToList()).OrThrowAsync();
    }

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

    public async Task ClearAsync(Guid wearableInstanceId)
    {
        var ids = (await LoadAsync(wearableInstanceId)).Select(o => o.Id).ToList();
        if (ids.Count > 0)
        {
            await equipmentOptionDao.TryDeleteAsync(ids).OrThrowAsync();
        }
    }

    public async Task MoveAsync(Guid shellInstanceId, Guid wearableInstanceId)
    {
        var moved = await LoadAsync(shellInstanceId);
        var copies = moved.Select(o => o.CopyFor(wearableInstanceId)).ToList();
        var replaced = (await LoadAsync(wearableInstanceId)).Concat(moved).Select(o => o.Id).ToList();
        await equipmentOptionDao.TryInsertOrUpdateAsync(copies).OrThrowAsync();
        if (await equipmentOptionDao.TryDeleteAsync(replaced) == null)
        {
            // Best effort: the write that would undo the copies is the kind that just failed.
            _ = await equipmentOptionDao.TryDeleteAsync(copies.Select(o => o.Id).ToList());
            throw new DaoWriteFailedException();
        }
    }

    private IEnumerable<(byte Type, int Minimum, int Maximum)> Pool(bool weapon, byte level) => weapon
        ? shellService.GetWeaponOptions(level).Select(o => ((byte)o.Type, o.Minimum, o.Maximum))
        : shellService.GetArmorOptions(level).Select(o => ((byte)o.Type, o.Minimum, o.Maximum));

    private int Pick(int count) => Math.Min((int)(random.NextDouble() * count), count - 1);
}
