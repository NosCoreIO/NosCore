//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.ExperienceShareService;
using NosCore.Algorithm.LevelPenaltyService;
using NosCore.Algorithm.LowLevelBoostService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.ScriptedInstanceService;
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
    IGameEventDispatcher gameEvents,
    IScriptedInstanceService scriptedInstances) : IKillExperienceService
{
    // Flat fairy XP granted per qualifying kill.
    private const int FairyXpRate = 1;
    private const int NotFirstBlowExperienceDivisor = 3;
    private const int PartyBonusDamagePercent = 11;
    // By how many members did their part of the damage.
    private static readonly double[] PartyBonus = [1, 1, 1.5, 2.1];
    // From this level on, a monster's job experience does not shrink with the level gap.
    private const byte FullJobExperienceMonsterLevel = 70;

    // Whoever lands the last blow earns the whole kill, however little of the damage was theirs, and
    // shares it by level with their party. The members of a raid team each earn only their own kills.
    public async Task AwardAsync(MonsterKill kill)
    {
        if (Finisher(kill) is not { } finisher)
        {
            return;
        }

        var inParty = finisher.Group.Type == GroupType.Group;
        var present = inParty ? finisher.PartyOn(kill.Map.EcsWorld) : [finisher];
        var members = inParty ? [.. present, .. MembersInOtherRooms(finisher, kill.Map)] : present;
        var levelSum = members.Sum(m => m.Level);
        var partyBonus = 1d;
        // The first hitter may have left the map since, but their party still counts as first.
        var landedFirst = kill.FirstHitCharacterId is not { } first || finisher.CharacterId == first
            || (inParty && finisher.Group.IsMember(first));
        if (landedFirst)
        {
            // Only the members' own blows count, not their pets' or partners'.
            var fighters = present.Count(m => kill.Hits.TryGetValue(m.Entity, out var damage)
                && damage * 100L >= kill.Victim.MaxHp * (long)PartyBonusDamagePercent);
            partyBonus = PartyBonus[Math.Min(fighters, PartyBonus.Length - 1)];
        }
        else if (inParty)
        {
            await finisher.SendPacketAsync(finisher.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotFirstAttaquantExperienceReduced));
        }

        // A member lying dead still counts towards the split but earns nothing from it.
        foreach (var member in members.Where(m => m.Hp > 0))
        {
            var share = partyBonus * experienceShareService.GetExperienceShare(member.Level, levelSum);
            if (member.World != kill.Map.EcsWorld)
            {
                gameEvents.RaiseElsewhere(new PartyKillExperienceElsewhereEvent(member, kill.Mob, share, landedFirst));
                continue;
            }

            await AwardMemberAsync(member, kill.Mob, share, landedFirst);
        }
    }

    // On the open world a party shares only on the map of the kill; in a time-space, wherever its members are in it.
    private List<PlayerComponentBundle> MembersInOtherRooms(PlayerComponentBundle finisher, MapInstance map) =>
        finisher.Group.MembersInJoiningOrder
            .Where(m => m.World != map.EcsWorld && m.World.IsAlive(m.Entity) && m.MapInstance is { } room
                && scriptedInstances.AreInOneRun(map.MapInstanceId, room.MapInstanceId))
            .ToList();

    // When an escort or nobody at all lands the last blow, the player who dealt the most stands in.
    private PlayerComponentBundle? Finisher(MonsterKill kill) =>
        kill.Killer.ControllingPlayer(sessionRegistry) is { } player && player.World == kill.Map.EcsWorld && player.World.IsAlive(player.Entity)
            ? player
            : kill.TopDamageDealer();

    private bool RidesWithoutPartyExperience(PlayerComponentBundle player) =>
        player.IsVehicled && player.Group.Count > 1
        && itemCatalog.GetItem(player.VehicleVNum) is { NoPartyExperienceWhileRidden: true };

    public async Task AwardMemberAsync(PlayerComponentBundle player, NpcMonsterDto mob, double share, bool landedFirst)
    {
        var bonus = experienceBonusService.GetBonus(player);
        var rate = player.MapInstance?.XpRate ?? 1;
        var levelGapPenalty = levelPenaltyService.GetExperiencePenalty(player.Level, mob.Level);
        var killXp = mob.Xp * share * levelGapPenalty * rate;
        if (!landedFirst)
        {
            killXp /= NotFirstBlowExperienceDivisor;
        }

        var levelXp = bonus.ApplyToExperience((long)(killXp * lowLevelBoostService.GetExperienceBoost(player.Level)));
        var jobLevelGapPenalty = mob.Level >= FullJobExperienceMonsterLevel ? 1 : levelGapPenalty;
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

        var credited = 0L;
        if (!bonus.NoExperience && !RidesWithoutPartyExperience(player)
            && !await penaltyService.IsRunningAsync(player.AccountId, PenaltyType.BlockExp))
        {
            await experienceProgression.AddExperienceAsync(player, levelXp, jobXp, heroXp, spXp, fairyXp);
            credited = (long)killXp;
        }

        await gameEvents.RaiseAsync(new MonsterKillCreditedEvent(player, mob, credited, bonus));
    }
}
