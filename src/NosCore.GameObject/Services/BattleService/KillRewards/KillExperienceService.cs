//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arch.Core;
using NosCore.Algorithm.ExperienceShareService;
using NosCore.Algorithm.LevelPenaltyService;
using NosCore.Algorithm.LowLevelBoostService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

public sealed class KillExperienceService(
    IExperienceProgressionService experienceProgression,
    IExperienceBonusService experienceBonusService,
    IExperienceShareService experienceShareService,
    ILevelPenaltyService levelPenaltyService,
    ILowLevelBoostService lowLevelBoostService,
    ISpExperienceService spExperienceService,
    IPenaltyService penaltyService,
    IItemCatalog itemCatalog,
    ISessionRegistry sessionRegistry,
    IGameEventDispatcher gameEvents) : IKillExperienceService
{
    // Flat fairy XP granted per qualifying kill.
    private const int FairyXpRate = 1;
    private const int NotFirstBlowExperienceDivisor = 3;

    // A group splits the kill by its members' summed damage. Each member on the map receives
    // the group's part times their level's share of it, whether they hit the monster or not.
    public async Task AwardAsync(MonsterKill kill)
    {
        var parties = new Dictionary<long, (List<PlayerComponentBundle> Members, int Damage)>();
        foreach (var (handle, damage) in kill.Hits)
        {
            if (!TryFindHunter(kill, handle, out var player))
            {
                continue;
            }

            var key = PartyKey(player);
            if (parties.TryGetValue(key, out var party))
            {
                parties[key] = (party.Members, party.Damage + damage);
                continue;
            }

            parties[key] = (player.PartyOn(kill.Victim.MapInstance.EcsWorld), damage);
        }

        foreach (var (members, damage) in parties.Values.Where(p => p.Members.Count > 0))
        {
            var share = damage / (double)kill.TotalDamage;
            var levelSum = members.Sum(m => m.Level);
            // The first hitter may have left the map since, but their party still counts as first.
            var landedFirst = kill.FirstHitCharacterId is not { } first
                || members.Any(m => m.CharacterId == first || m.Group.IsMember(first));
            // A member lying dead still counts towards the split but earns nothing from it.
            foreach (var member in members.Where(m => m.Hp > 0))
            {
                await AwardMemberAsync(member, kill.Mob,
                    share * experienceShareService.GetExperienceShare(member.Level, levelSum), landedFirst);
            }
        }
    }

    // A pet or partner earns its owner the experience of the blows it lands, as long as the owner
    // is on the victim's map.
    private bool TryFindHunter(MonsterKill kill, Entity handle, out PlayerComponentBundle player)
    {
        if (kill.TryFindPlayer(handle, out player))
        {
            return true;
        }

        var world = kill.Map.EcsWorld;
        if (world.IsAlive(handle) && world.TryGetComponent<MateStateComponent>(handle) is { } mate
            && sessionRegistry.Character(mate.OwnerId) is { } owner && owner.World == world && world.IsAlive(owner.Entity))
        {
            player = owner;
            return true;
        }

        player = default;
        return false;
    }

    private bool RidesWithoutPartyExperience(PlayerComponentBundle player) =>
        player.IsVehicled && player.Group.Count > 1
        && itemCatalog.GetItem(player.VehicleVNum) is { NoPartyExperienceWhileRidden: true };

    private static long PartyKey(PlayerComponentBundle player) =>
        player.Group.Count > 1 ? player.Group.GroupId : -player.CharacterId - 1;

    private async Task AwardMemberAsync(PlayerComponentBundle player, NpcMonsterDto mob, double share, bool landedFirst)
    {
        var bonus = experienceBonusService.GetBonus(player);
        var rate = player.MapInstance?.XpRate ?? 1;
        var levelGapPenalty = levelPenaltyService.GetExperiencePenalty(player.Level, mob.Level);
        var baseLevelXp = (long)(mob.Xp * share * levelGapPenalty
            * lowLevelBoostService.GetExperienceBoost(player.Level) * rate);
        if (!landedFirst)
        {
            baseLevelXp /= NotFirstBlowExperienceDivisor;
            await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotFirstAttaquantExperienceReduced));
        }

        var levelXp = bonus.ApplyToExperience(baseLevelXp);
        // A hero-level character's job experience kept its full value against monsters 12 to 22 levels
        // below it in a trace, while every character without one lost the same share as its level
        // experience; that single character is all that backs the exemption.
        var jobLevelGapPenalty = player.HeroLevel > 0 ? 1 : levelGapPenalty;
        var baseJobXp = mob.JobXp * share * jobLevelGapPenalty * rate;
        var jobXp = bonus.ApplyToJobExperience((long)(baseJobXp * lowLevelBoostService.GetJobExperienceBoost(player.Level)));
        var heroXp = bonus.ApplyToHeroExperience((long)(mob.HeroXp * share * levelGapPenalty * rate));

        var spXp = 0L;
        if (player.UseSp)
        {
            var spInstance = player.Inventory
                .LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)
                ?.ItemInstance as SpecialistInstance;
            if (spInstance != null)
            {
                spXp = (long)(baseJobXp * spExperienceService.GetKillMultiplier(spInstance.SpLevel));
                jobXp /= spExperienceService.GetJobExperienceDivisor(spInstance.SpLevel);
            }
        }

        // Fairy XP is a flat per-kill grant gated on the mob being within ±15 levels
        // of the player. Out-of-bracket kills grant nothing,
        // so early-game farming doesn't power-level fairies on low-level mobs.
        var fairyXp = 0;
        if (Math.Abs(player.Level - mob.Level) <= 15)
        {
            fairyXp = bonus.ApplyToFairyExperience(FairyXpRate);
        }

        var gained = 0L;
        if (!bonus.NoExperience && !RidesWithoutPartyExperience(player)
            && !await penaltyService.IsRunningAsync(player.AccountId, PenaltyType.BlockExp))
        {
            await experienceProgression.AddExperienceAsync(player, levelXp, jobXp, heroXp, spXp, fairyXp);
            gained = levelXp;
        }

        await gameEvents.RaiseAsync(new MonsterKillCreditedEvent(player, mob, gained, bonus));
    }
}
