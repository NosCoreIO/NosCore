//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Algorithm.FairyExperienceService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.ExperienceShareService;
using NosCore.Algorithm.LevelPenaltyService;
using NosCore.Algorithm.MateExperienceService;
using NosCore.Algorithm.LowLevelBoostService;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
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
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

public sealed class KillExperienceService(
    IExperienceProgressionService experienceProgression,
    IExperienceBonusService experienceBonusService,
    IExperienceShareService experienceShareService,
    IMateProgressionService mateProgressionService,
    ILevelPenaltyService levelPenaltyService,
    ILowLevelBoostService lowLevelBoostService,
    ISpExperienceService spExperienceService,
    IFairyExperienceService fairyExperienceService,
    IPenaltyService penaltyService,
    IBuffService buffService,
    ICardCatalog cardCatalog,
    IItemCatalog itemCatalog,
    INpcCombatCatalog combatCatalog,
    ISessionRegistry sessionRegistry,
    IGameEventDispatcher gameEvents,
    IScriptedInstanceService scriptedInstances) : IKillExperienceService
{
    // Whoever lands the last blow earns the whole kill, however little of the damage was theirs, and
    // shares it by level and champion level with their party. The members of a raid team each earn only their own kills.
    public async Task AwardAsync(MonsterKill kill)
    {
        if (Finisher(kill) is not { } finisher)
        {
            return;
        }

        var inParty = finisher.Group.Type == GroupType.Group;
        var present = inParty ? finisher.PartyOn(kill.Map.EcsWorld) : [finisher];
        var members = inParty ? [.. present, .. MembersInOtherRooms(finisher, kill.Map)] : present;
        var partyWeight = members.Sum(ShareWeight);
        var partyBonus = 1d;
        // A member who struck first and then left for another map counts as an outsider.
        var landedFirst = kill.FirstHitCharacterId is not { } first || finisher.CharacterId == first
            || members.Any(m => m.CharacterId == first);
        if (landedFirst)
        {
            // Only the members' own blows count, not their pets' or partners'.
            var fighters = present.Count(m => kill.Hits.TryGetValue(m.Entity, out var damage)
                && experienceShareService.CountsForPartyBonus(damage, kill.Victim.MaxHp));
            partyBonus = experienceShareService.GetPartyBonus(fighters);
        }
        else if (inParty)
        {
            await finisher.SendPacketAsync(finisher.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotFirstAttaquantExperienceReduced));
        }

        // A member lying dead still counts towards the split but earns nothing from it.
        await members.ForEachPlayerAsync(async member =>
        {
            if (member.Hp <= 0)
            {
                return;
            }

            var share = partyBonus * experienceShareService.GetExperienceShare(ShareWeight(member), partyWeight);
            if (member.World != kill.Map.EcsWorld)
            {
                gameEvents.RaiseElsewhere(new PartyKillExperienceElsewhereEvent(member, kill.Mob, share, landedFirst));
                return;
            }

            await AwardMemberAsync(member, kill.Mob, share, landedFirst);
        });
    }

    private int ShareWeight(PlayerComponentBundle member) =>
        experienceShareService.GetShareWeight(member.Level, member.HeroLevel);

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
        var levelGapPenalty = player.MapInstance is { IsAct6OrLater: true }
            ? levelPenaltyService.GetLateActExperiencePenalty(player.Level, mob.Level)
            : levelPenaltyService.GetExperiencePenalty(player.Level, mob.Level);
        var killXp = mob.Xp * share * levelGapPenalty * rate;
        if (!landedFirst)
        {
            killXp /= experienceShareService.LateBlowDivisor;
        }

        var split = mateProgressionService.SplitKillExperience(player, killXp);
        var levelXp = bonus.ApplyToExperience((long)(split.Owner * lowLevelBoostService.GetExperienceBoost(player.Level)));
        var jobLevelGapPenalty = levelPenaltyService.GetJobExperiencePenalty(player.Level, mob.Level);
        var baseJobXp = mob.JobXp * share * jobLevelGapPenalty * rate;
        var jobXp = bonus.ApplyToJobExperience((long)baseJobXp * lowLevelBoostService.GetJobExperienceBoost(player.Level));
        var heroLevelGapPenalty = levelPenaltyService.GetHeroLevelPenalty(player.HeroLevel, mob.HeroLevel);
        var heroXp = combatCatalog.GivesChampionExperience(player.MapInstance?.Map.MapId ?? 0)
            ? bonus.ApplyToHeroExperience(mateProgressionService.SplitKillExperience(player,
                mob.HeroXp * share * levelGapPenalty * heroLevelGapPenalty * rate).Owner)
            : 0;

        var spXp = 0L;
        if (player.UseSp)
        {
            var spInstance = player.Inventory
                .LoadBySlotAndType(EquipmentType.Sp, NoscorePocketType.Wear)
                ?.ItemInstance as SpecialistInstance;
            if (spInstance != null)
            {
                spXp = IsAngler(player) ? 0 : (long)(baseJobXp * spExperienceService.GetKillMultiplier(spInstance.SpLevel)
                    * (100 + SpecialistExperienceBonus(player)) / 100);
                jobXp /= spExperienceService.GetJobExperienceDivisor(spInstance.SpLevel);
            }
        }

        var fairyXp = 0;
        if (levelPenaltyService.GivesFairyExperience(player.Level, mob.Level) && WornFairyLearnsHere(player))
        {
            fairyXp = bonus.ApplyToFairyExperience(fairyExperienceService.KillExperience);
        }

        var credited = default(KillExperienceSplit);
        if (!bonus.NoExperience && !RidesWithoutPartyExperience(player)
            && !await penaltyService.IsRunningAsync(player.AccountId, PenaltyType.BlockExp))
        {
            await experienceProgression.AddExperienceAsync(player, levelXp, jobXp, heroXp, spXp, fairyXp);
            credited = split;
        }

        await gameEvents.RaiseAsync(new MonsterKillCreditedEvent(player, mob, credited));
    }

    private int SpecialistExperienceBonus(PlayerComponentBundle player) =>
        buffService.GetActiveBuffs(player).Sum(b => cardCatalog.GetCard(b.CardId)?.SpecialistExperienceBonus ?? 0);

    // A Steam Drone only learns in Acts 9 and 10 and in hardcore raids.
    private static bool WornFairyLearnsHere(PlayerComponentBundle player) =>
        player.Inventory.LoadBySlotAndType(EquipmentType.Fairy, NoscorePocketType.Wear)?.ItemInstance is not WearableInstance { IsSteamDrone: true }
        || player.MapInstance is { ExpansionAct: 9 or 10 }
        || (player.MapInstance is { MapInstanceType: MapInstanceType.RaidInstance } && player.Group.IsHardcore);

    // The Angler card only learns by fishing.
    private static bool IsAngler(PlayerComponentBundle player) =>
        player.Skills.Values.Any(skill => skill.Skill?.Trigger == SkillTrigger.CastLine);
}
