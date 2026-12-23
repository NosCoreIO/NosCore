//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Algorithm.LevelPenaltyService;
using NosCore.Algorithm.MonsterGoldService;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

public sealed class GoldKillLoot(
    INpcCombatCatalog catalog,
    IMonsterGoldService monsterGoldService,
    ILevelPenaltyService levelPenaltyService,
    IItemCatalog itemCatalog,
    IItemGenerationService itemGenerationService,
    IMapItemGenerationService mapItemGenerationService,
    IGroupLootService groupLootService,
    ILootBonusService lootBonus,
    IOptions<WorldConfiguration> worldConfiguration,
    IRandomProvider random,
    ILogger<GoldKillLoot> logger,
    ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IKillLoot
{
    // The traces show gold on 8 of 159 kills of open-map monsters near the player's level. They hold no kill whose
    // loot every attacker shares, so those still always pay.
    private const int ChancePercent = 5;
    private const int SharedChancePercent = 100;

    private const int RollScale = 10_000;

    public int Order => 200;

    public async Task DropAsync(MonsterKill kill, KillLoot loot)
    {
        var (victim, mob, mapInstance) = (kill.Victim, kill.Mob, kill.Map);
        if (!mapInstance.Kind.DropsGold)
        {
            return;
        }

        var (minGold, maxGold) = monsterGoldService.GetGoldDrop(mob.Level);
        var goldAmount = random.Next(minGold, maxGold + 1) * catalog.GetGoldMultiplier(mapInstance.Map.MapId);
        var chance = kill.SharesLoot() ? SharedChancePercent : ChancePercent;
        var share = loot.Owner is { } owner ? levelPenaltyService.GetGoldPenalty(owner.Level, mob.Level) : 1;
        if (random.Next(0, RollScale) >= chance * share * RollScale / 100)
        {
            return;
        }

        if (goldAmount <= 0 || itemCatalog.GetItemWithEffect(ItemEffectType.Gold) is not { } gold) return;

        if (kill.SharesLoot())
        {
            foreach (var attacker in kill.Attackers())
            {
                await GiveAsync(attacker, gold, goldAmount);
            }

            return;
        }

        try
        {
            var goldItem = itemGenerationService.Create(gold.VNum, (short)System.Math.Min(goldAmount, short.MaxValue));
            var dropOwner = NextOwner(kill, loot);
            var hunter = dropOwner == null ? null : loot.Owner;
            var dropped = mapItemGenerationService.Create(mapInstance, goldItem, victim.PositionX, victim.PositionY,
                dropOwner, hunter is { } partyHunter && groupLootService.LootsAsParty(partyHunter));
            if (hunter is { } announcer)
            {
                await groupLootService.AnnounceDropAsync(announcer, gold.VNum);
            }

            await mapInstance.SendPacketAsync(dropped.GenerateDrop());
        }
        catch (System.Exception ex)
        {
            logger.LogWarning(ex, logLanguage[LogLanguageKey.GOLD_DROP_SPAWN_FAILED], mob.NpcMonsterVNum);
        }
    }

    private long? NextOwner(MonsterKill kill, KillLoot loot) =>
        loot.Owner is { } dealer ? groupLootService.AssignOwner(dealer, kill.Victim) : null;

    private async Task GiveAsync(PlayerComponentBundle player, ItemDto gold, long amount)
    {
        var maxGold = worldConfiguration.Value.MaxGoldAmount;
        var bonus = lootBonus.GoldBonus(player, amount);
        if (player.Gold + amount + bonus > maxGold)
        {
            player.Gold = maxGold;
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.MaxGoldReached));
        }
        else
        {
            player.Gold += amount + bonus;
            await player.SendPacketAsync(player.GenerateGoldReceived(amount, gold.Name[player.AccountLanguage], bonus));
        }

        await player.SendPacketAsync(player.GenerateGold());
    }
}
