//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.FairyUpgradeService;
using NosCore.Data.Dto;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.FairyOptionService;

public sealed class FairyOptionService(IFairyUpgradeService fairyUpgradeService, IRandomProvider random) : IFairyOptionService
{
    private static readonly FairyOptionRank[] Ranks = Enum.GetValues<FairyOptionRank>();

    public IReadOnlyList<EquipmentOptionDto> RollNext(WearableInstance fairy)
    {
        var options = (fairy.EquipmentOptions ?? []).Where(o => o.Position <= fairy.Upgrade).ToList();
        var types = fairyUpgradeService.GetOptionTypes(fairy.Upgrade)
            .Where(type => options.All(o => o.Fairy() != type))
            .ToList();
        var added = new EquipmentOptionDto
        {
            Id = Guid.NewGuid(),
            WearableInstanceId = fairy.Id,
            Type = (byte)types[Pick(types.Count)],
            Position = (byte)(fairy.Upgrade + 1),
        };
        RollValue(added, options);
        return [.. options, added];
    }

    public IReadOnlyList<EquipmentOptionDto> Reroll(WearableInstance fairy, byte? keptPosition)
    {
        var options = (fairy.EquipmentOptions ?? []).OrderBy(o => o.Position).ToList();
        bool IsKept(EquipmentOptionDto option) => option.IsLocked || option.Position == keptPosition;
        var rolled = options.Where(IsKept).ToList();
        foreach (var option in options.Where(o => !IsKept(o)))
        {
            var again = option.CopyFor(fairy.Id);
            RollValue(again, rolled);
            rolled.Add(again);
        }

        return rolled.OrderBy(o => o.Position).ToList();
    }

    private void RollValue(EquipmentOptionDto option, IReadOnlyCollection<EquipmentOptionDto> others)
    {
        var rank = RollRank(others);
        var (minimum, maximum) = fairyUpgradeService.GetValueRange(option.Fairy(), rank);
        var step = fairyUpgradeService.GetValueStep(option.Fairy());
        option.Level = (byte)rank;
        option.Value = minimum + step * Pick((maximum - minimum) / step + 1);
    }

    private FairyOptionRank RollRank(IReadOnlyCollection<EquipmentOptionDto> others)
    {
        var open = Ranks
            .Where(rank => fairyUpgradeService.GetMaximumCount(rank) is not { } limit || others.Count(o => o.Level == (byte)rank) < limit)
            .ToList();
        var roll = random.NextDouble() * open.Sum(fairyUpgradeService.GetRankWeight);
        foreach (var rank in open)
        {
            roll -= fairyUpgradeService.GetRankWeight(rank);
            if (roll < 0)
            {
                return rank;
            }
        }

        return open[^1];
    }

    private int Pick(int count) => Math.Min((int)(random.NextDouble() * count), count - 1);
}
