//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Algorithm.BankService;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Data.Enumerations.Items;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerGoldExtensions
{
    public static async Task SetGoldAsync(this PlayerComponentBundle player, long gold, IItemCatalog itemCatalog)
    {
        player.Gold = gold;
        await player.SendPacketAsync(player.GenerateGold());
        if (itemCatalog.GetItemWithEffect(ItemEffectType.Gold) is { } goldItem)
        {
            await player.SendPacketAsync(player.GenerateGoldReceived(gold, goldItem.Name[player.AccountLanguage]));
        }
    }

    public static BankRankType GetBankRank(this PlayerComponentBundle player, IBankService bankService) =>
        player.HasBankVip ? BankRankType.Vip : bankService.GetRank(player.ReputIcon);

    public static long GetBankWithdrawalFee(this PlayerComponentBundle player, IBankService bankService) =>
        player.HasBankVip ? 0 : bankService.GetWithdrawalFee(player.ReputIcon);

    public static Task SendGoldAsync(this PlayerComponentBundle player) => player.SendPacketAsync(player.GenerateGold());

    // Checked and changed in one step, so two payments at once can't both see the same gold.
    public static bool TryAddGold(this PlayerComponentBundle player, long gold, long maxGold = long.MaxValue)
    {
        var added = false;
        player.Update((ref GoldComponent purse) =>
        {
            added = gold >= -purse.Gold && gold <= maxGold - purse.Gold;
            if (added)
            {
                purse = purse with { Gold = purse.Gold + gold };
            }
        });
        return added;
    }

    // Adds what fits under the most a player may carry and returns it. In one step, because what a bazaar sale or a
    // warehouse brings is added while the map plays on.
    public static long EarnGold(this PlayerComponentBundle player, long gold, long maxGold)
    {
        var earned = 0L;
        player.Update((ref GoldComponent purse) =>
        {
            earned = Math.Clamp(maxGold - purse.Gold, 0, Math.Max(0, gold));
            purse = purse with { Gold = purse.Gold + earned };
        });
        return earned;
    }

    // As above, showing the purse and saying so when not all of it fitted: a line naming the gold must name what is returned.
    public static async Task<long> EarnGoldAsync(this PlayerComponentBundle player, long gold, long maxGold)
    {
        var earned = player.EarnGold(gold, maxGold);
        await player.SendPacketAsync(player.GenerateGold());
        if (earned < gold)
        {
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MaxGoldReached));
        }

        return earned;
    }

    // For callers that send their packets as one batch.
    public static GoldPacket TakeGold(this PlayerComponentBundle player, long gold)
    {
        player.Gold -= gold;
        return player.GenerateGold();
    }

    public static Task SpendGoldAsync(this PlayerComponentBundle player, long gold) =>
        gold > 0 ? player.SendPacketAsync(player.TakeGold(gold)) : Task.CompletedTask;

    public static async Task<bool> CanPayAsync(this PlayerComponentBundle player, long gold, IPacket? refusal = null)
    {
        if (player.Gold >= gold)
        {
            return true;
        }

        await player.SendPacketAsync(refusal ?? player.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughGold));
        return false;
    }

    public static async Task<bool> TrySpendGoldAsync(this PlayerComponentBundle player, long gold, IPacket? refusal = null)
    {
        if (!await player.CanPayAsync(gold, refusal))
        {
            return false;
        }

        await player.SpendGoldAsync(gold);
        return true;
    }
}
