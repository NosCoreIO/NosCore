//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Arch.Core;
using NodaTime;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ShopService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Ecs;

// The components each kind of entity is born with on a map.
public static class MapWorldSpawns
{
    public static Entity CreateMonster(
        this MapWorld world,
        int monsterId,
        NpcMonsterDto npcMonster,
        MapInstance mapInstance,
        short positionX,
        short positionY,
        byte direction,
        short firstX,
        short firstY,
        bool isMoving,
        bool isHostile,
        bool isDisabled,
        bool respawns = true)
    {
        var now = world.Now;
        return world.Exclusive(w =>
        {
            var entity = w.Create(
                new EntityIdentityComponent(monsterId, VisualType.Monster),
                new HealthComponent(npcMonster.MaxHp, npcMonster.MaxHp, true),
                new ManaComponent(npcMonster.MaxMp, npcMonster.MaxMp),
                new PositionComponent(positionX, positionY, direction, mapInstance.MapInstanceId),
                new VisualComponent(MonsterBundleExtensions.SpawnLook(npcMonster), 0, 0, 0, false, false, false),
                new NpcDataComponent(npcMonster.NpcMonsterVNum, npcMonster.Race, npcMonster.Level, npcMonster.HeroLevel, npcMonster.Speed, 10),
                new SpawnComponent(firstX, firstY, isMoving, isHostile),
                new EffectComponent(npcMonster.EffectIdConstantly, MonsterBundleExtensions.AuraDelayMilliseconds),
                new TimingComponent(now, now, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue),
                new NpcStateComponent(npcMonster, mapInstance, null, isDisabled),
                new NpcShopComponent(null),
                new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
                new AggroComponent(VisualType.Object, 0, Instant.MinValue),
                new ChasePathComponent(null),
                new SkillCooldownComponent(new Dictionary<short, Instant>(), Instant.MinValue),
                new HitListComponent(new Dictionary<Entity, int>()),
                new RespawnComponent(null, respawns),
                new ScriptedMonsterComponent(false, null, null, [], false),
                new ObjectiveMarkComponent(false),
                new FactionComponent(npcMonster.Faction),
                new ModeCallsComponent()
            );
            return entity;
        });
    }

    public static Entity CreateNpc(
        this MapWorld world,
        int npcId,
        NpcMonsterDto npcMonster,
        MapInstance mapInstance,
        short positionX,
        short positionY,
        byte direction,
        short firstX,
        short firstY,
        bool isMoving,
        bool isDisabled,
        short? dialog,
        short effect,
        short effectDelay,
        Shop? shop,
        bool respawns = true)
    {
        var now = world.Now;
        return world.Exclusive(w =>
        {
            var entity = w.Create(
                new EntityIdentityComponent(npcId, VisualType.Npc),
                new HealthComponent(npcMonster.MaxHp, npcMonster.MaxHp, true),
                new ManaComponent(npcMonster.MaxMp, npcMonster.MaxMp),
                new PositionComponent(positionX, positionY, direction, mapInstance.MapInstanceId),
                // NoAttack is strictly a "locked/untargetable" state flag here (the faction
                // rule in Hostility.CanAttack is what actually protects NPCs from
                // players — NPCs and players are allies). NPCs default to unlocked so
                // monsters can land hits on them.
                new VisualComponent(0, 0, 0, 0, false, false, false),
                new NpcDataComponent(npcMonster.NpcMonsterVNum, npcMonster.Race, npcMonster.Level, 0, npcMonster.Speed, 10),
                new SpawnComponent(firstX, firstY, isMoving, npcMonster.IsHostile),
                new EffectComponent(effect, effectDelay),
                new TimingComponent(now, now, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue),
                new NpcStateComponent(npcMonster, mapInstance, dialog, isDisabled),
                new NpcShopComponent(shop),
                new RecipesComponent(null),
                new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
                new AggroComponent(VisualType.Object, 0, Instant.MinValue),
                new ChasePathComponent(null),
                new SkillCooldownComponent(new Dictionary<short, Instant>(), Instant.MinValue),
                new HitListComponent(new Dictionary<Entity, int>()),
                new RespawnComponent(null, respawns),
                new EscortComponent(false, 0),
                new ScriptedNpcComponent(null, false),
                new HarvestComponent(Instant.MinValue, 0),
                new SignpostComponent(0, null, Instant.MinValue),
                new HiddenTimeSpaceStoneComponent(0, 0, null),
                WalkAllowanceComponent.Fresh
            );
            w.Add(entity, new FactionComponent(npcMonster.Faction));
            return entity;
        });
    }

    public static Entity CreateMate(
        this MapWorld world,
        int visualId,
        Services.MateService.Mate mate,
        MapInstance mapInstance,
        short positionX,
        short positionY,
        byte direction)
    {
        var now = world.Now;
        var (maxHp, maxMp) = mate.OwnMaxima;
        return world.Exclusive(w =>
        {
            var entity = w.Create(
                new EntityIdentityComponent(visualId, VisualType.Npc),
                new HealthComponent(mate.Hp, maxHp, true),
                new ManaComponent(mate.Mp, maxMp),
                new PositionComponent(positionX, positionY, direction, mapInstance.MapInstanceId),
                new VisualComponent(0, 0, 0, 0, false, false, false),
                new NpcDataComponent(mate.VNum, mate.NpcMonster.Race, mate.Level, 0, mate.NpcMonster.Speed, 10),
                new SpawnComponent(positionX, positionY, false, false),
                mate.AmbientEffect(),
                new TimingComponent(now, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue),
                new NpcStateComponent(mate.NpcMonster, mapInstance, null, false),
                new NpcShopComponent(null),
                new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
                new AggroComponent(VisualType.Object, 0, Instant.MinValue),
                new ChasePathComponent(null),
                new SkillCooldownComponent(mate.SkillsReadyAt, Instant.MinValue),
                new SkillResetComponent(new Dictionary<long, Instant>()),
                new MateStateComponent(mate, mate.CharacterId, Entity.Null),
                new FactionComponent(default),
                new HitListComponent(new Dictionary<Entity, int>())
            );
            w.Add(entity, new EntityLocationComponent(new EntityLocation(world, entity)));
            w.Add(entity, WalkAllowanceComponent.Fresh);
            return entity;
        });
    }

    public static Entity CreateMapItem(
        this MapWorld world,
        long visualId,
        short vNum,
        short amount,
        Guid mapInstanceId,
        short positionX,
        short positionY,
        long? ownerId,
        Instant droppedAt,
        Guid itemInstanceId,
        IItemInstance? itemInstance,
        bool partyLoot = false,
        bool forQuest = false)
    {
        return world.Exclusive(w =>
        {
            var entity = w.Create(
                new EntityIdentityComponent(visualId, VisualType.Object),
                new PositionComponent(positionX, positionY, 0, mapInstanceId),
                new MapItemDataComponent(vNum, amount, ownerId, droppedAt, itemInstanceId, itemInstance, partyLoot, forQuest)
            );
            return entity;
        });
    }

    public static Entity CreatePlayer(this MapWorld world, PlayerSpawn spawn)
    {
        var now = world.Now;
        var characterId = spawn.Character.CharacterId;
        var authority = spawn.Account.Authority;
        return world.Exclusive(w =>
        {
            // The player counts as changing map until they enter this one, so its ticks leave alone what is still being loaded.
            var entity = w.Create(
                new EntityIdentityComponent((int)characterId, VisualType.Player),
                new HealthComponent(0, spawn.MaxHp, true),
                new ManaComponent(0, spawn.MaxMp),
                new PositionComponent(spawn.PositionX, spawn.PositionY, 2, spawn.MapInstanceId),
                new VisualComponent(0, 0, 0, 0, false, false, false),
                new AppearanceComponent(default, default, default, default, 0, 100),
                new ExperienceComponent(0, 0, 0, 0, 0, 0),
                new GoldComponent(0, spawn.Account.BankMoney),
                new ReputationComponent(0, 0, 0),
                new SpComponent(0, 0, 0),
                new NameComponent(spawn.Character.Name ?? string.Empty, spawn.NamePrefix),
                new CombatComponent(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
                new BuffStateComponent(new ConcurrentDictionary<short, BuffInstance>()),
                new PlayerComponent(spawn.Account.AccountId, characterId, authority >= AuthorityType.GameMaster, spawn.Character.ServerId),
                new PlayerFlagsComponent(false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, false, authority, FormState.Self, false, CamouflageType.Shown),
                new TimingComponent(now, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue, Instant.MinValue),
                new SpeedComponent(spawn.Speed),
                new PlayerStateComponent(spawn.Account, spawn.Script, true, false, OccupationState.Free, now, now, 0, 0, now),
                new DigestionComponent(new DigestionState()),
                PendingDelayComponent.Fresh,
                WalkAllowanceComponent.Fresh,
                NpcDialogComponent.Fresh,
                ListedTargetsComponent.Fresh,
                MinigameSessionComponent.Fresh
            );
            w.Add(entity, new HitListComponent(new Dictionary<Entity, int>()));
            w.Add(entity, new WayHomeComponent(new HomeCell(spawn.Character.MapId, spawn.Character.MapX, spawn.Character.MapY), null));
            w.Add(entity, new SkillResetComponent(new Dictionary<long, Instant>()));
            w.Add(entity, new FactionComponent(default));
            w.Add(entity, WalkTrailComponent.Fresh);
            w.Add(entity, SkillComboComponent.Fresh);
            w.Add(entity, WarehouseWindowComponent.Fresh);
            w.Add(entity, new ChargeComponent(null));
            w.Add(entity, default(FishingComponent));
            w.Add(entity, default(StoredDamageComponent));
            w.Add(entity, default(ExtraVitalsComponent));
            w.Add(entity, FalconComponent.Fresh);
            w.Add(entity, new FollowUpSkillComponent(0, Instant.MinValue));
            w.Add(entity, default(CardOfferComponent));
            w.Add(entity, default(SpecialistGaugeComponent));
            w.Add(entity, new SunWolfOwnerComponent(0, Instant.MinValue));
            w.Add(entity, SunWolfComponent.Fresh);
            w.Add(entity, TeleportMarkComponent.Fresh);
            w.Add(entity, EnergyFieldSearchComponent.Fresh);
            w.Add(entity, new EntityLocationComponent(new EntityLocation(world, entity)));
            w.Add(entity, default(Act4RecordComponent));
            w.Add(entity, default(GlacernonStayComponent));
            w.Add(entity, default(LandOfLifeTimeComponent));
            w.Add(entity, default(ArenaRecordComponent));
            w.Add(entity, default(RaidRecordComponent));
            w.Add(entity, default(ArenaScoreComponent));
            w.Add(entity, default(MateSlotsComponent));
            w.Add(entity, default(CharacterRecordComponent));
            w.Add(entity, default(CoupleEffectComponent));
            w.Add(entity, default(RaidTeamMarkComponent));
            w.Add(entity, new EffectComponent(0, PlayerBundleExtensions.WornEffectInterval));
            CharacterMapping.Load(spawn.Character, new PlayerComponentBundle(entity, world));
            return entity;
        });
    }
}
