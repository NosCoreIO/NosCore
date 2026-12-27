//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Database.Mapping;
using NosCore.Data.Enumerations.Interaction;
using AutoFixture;
using AutoFixture.Kernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NodaTime;
using NosCore.Algorithm.HpService;
using NosCore.Algorithm.MpService;
using NosCore.Core.Configuration;
using NosCore.Core.Encryption;
using NosCore.Core.I18N;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Packets.Enumerations;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Services.ShopService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.GameObject.Services.ServicePriceService;
using NosCore.Data.WebApi;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.PacketHandlerService;
using NosCore.PacketHandlers.Generated;
using NosCore.Networking;
using NosCore.Networking.SessionGroup;
using NosCore.PacketHandlers.Bazaar;
using NosCore.PacketHandlers.CharacterScreen;
using NosCore.PacketHandlers.Friend;
using NosCore.PacketHandlers.Inventory;
using NosCore.Packets.Interfaces;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared.AutoFixture;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Character = NosCore.Database.Entities.Character;
using InventoryItemInstance = NosCore.Database.Entities.InventoryItemInstance;
using Item = NosCore.GameObject.Services.ItemGenerationService.Item.Item;
using ItemInstance = NosCore.Database.Entities.ItemInstance;
using Map = NosCore.GameObject.Map.Map;
using MapMonster = NosCore.Database.Entities.MapMonster;
using MapNpc = NosCore.Database.Entities.MapNpc;
using Miniland = NosCore.Database.Entities.Miniland;
using Portal = NosCore.Database.Entities.Portal;
using ShopItem = NosCore.Database.Entities.ShopItem;
using NosCore.GameObject.Services.PlayerActionLogService;

namespace NosCore.Tests.Shared
{
    /// <summary>
    /// One game world per test: an in-memory database, three loaded maps, a clock and a session registry,
    /// plus a <see cref="NosCoreFixture"/> that builds any service or handler against them.
    /// </summary>
    /// <remarks>
    /// <c>Create&lt;T&gt;()</c> resolves the world's maps, DAOs, items and shared state as real objects and
    /// mocks everything else. <c>Freeze&lt;Mock&lt;IDep&gt;&gt;()</c> first to set one up.
    /// </remarks>
    public sealed class TestWorld : IAsyncDisposable
    {
        public const short TestMapId = 0;
        public const short ShopMapId = 1;
        public const short MinilandMapId = 20001;

        private static readonly ConditionalWeakTable<ClientSession, TestWorld> SessionWorlds = new();

        // Every map instance holds an ECS world that its library keeps reachable until it is disposed,
        // so each test's worlds are disposed when the test ends (see TestWorldLifetime).
        private static readonly AsyncLocal<ConcurrentBag<TestWorld>?> CreatedInTest = new();

        private int _lastId = 100;
        private bool _ownsDatabase;
        private readonly ConcurrentBag<ClientSession> _sessions = [];
        private readonly List<MapDto> _maps = new()
        {
            BlankMap(TestMapId, "testMap", false), BlankMap(ShopMapId, "shopMap", true), BlankMap(MinilandMapId, "miniland", true)
        };

        private TestWorld(DbContextOptions<NosCoreContext> options)
        {
            Fixture = new NosCoreFixture();
            Clock = Fixture.Create<TestClock>();
            SessionRegistry = Fixture.Create<SessionRegistry>();
            WorldConfiguration = Fixture.Create<IOptions<WorldConfiguration>>();
            LogLanguageLocalizer = Fixture.Create<ILogLanguageLocalizer<LogLanguageKey>>();
            GameLanguageLocalizer = Fixture.Create<IGameLanguageLocalizer>();
            SessionGroupFactory = Fixture.Create<ISessionGroupFactory>();
            DistanceCalculator = Fixture.Create<IHeuristic>();

            PubSubHub = Fixture.Freeze<Mock<IPubSubHub>>();
            ChannelHub = Fixture.Freeze<Mock<IChannelHub>>();
            FriendHub = Fixture.Freeze<Mock<IFriendHub>>();
            FriendHub.Setup(s => s.GetFriendsAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>());
            BlacklistHub = Fixture.Freeze<Mock<IBlacklistHub>>();
            ActionLog = Fixture.Freeze<Mock<IPlayerActionLogService>>();
            BlacklistHub.Setup(s => s.GetBlacklistedAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>());
            Fixture.UseReal<GameObject.Services.BlackListService.IBlacklistCacheService, GameObject.Services.BlackListService.BlacklistCacheService>();
            // Every roll lands on its lowest value unless a test scripts its own.
            Random = Fixture.Freeze<Mock<GameObject.Services.BattleService.IRandomProvider>>();
            Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns((int min, int _) => min);

            DbContextBuilder = () => new NosCoreContext(options);
            Fixture.Inject(DbContextBuilder);
            Fixture.Inject<IDaoTransactionScope>(new DaoTransactionScope(DbContextBuilder));
            // Saves go through unless a test makes them fail: a refused save undoes what it was meant to store.
            var saves = new Mock<GameObject.Services.SaveService.ISaveService>();
            saves.Setup(s => s.SaveAsync(It.IsAny<ClientSession>())).ReturnsAsync(true);
            saves.Setup(s => s.SaveAsync(It.IsAny<ClientSession>(), It.IsAny<Func<Task<bool>>>()))
                .Returns((ClientSession _, Func<Task<bool>> alongside) => alongside());
            saves.Setup(s => s.SaveTogetherAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<PlayerComponentBundle>())).ReturnsAsync(true);
            Fixture.Inject(saves.Object);

            AccountDao = Dao<Account, AccountDto, long>();
            CharacterDao = Dao<Character, CharacterDto, long>();
            CharacterRelationDao = Dao<CharacterRelation, CharacterRelationDto, Guid>();
            MateDao = Dao<Mate, MateDto, long>();
            MinilandDao = Dao<Miniland, MinilandDto, Guid>();
            MinilandObjectDao = Dao<MinilandObject, MinilandObjectDto, Guid>();
            ItemInstanceDao = Dao<ItemInstance, IItemInstanceDto?, Guid>();
            InventoryItemInstanceDao = Dao<InventoryItemInstance, InventoryItemInstanceDto, Guid>();
            StaticBonusDao = Dao<StaticBonus, StaticBonusDto, long>();
            MapMonsterDao = Dao<MapMonster, MapMonsterDto, int>();
            MapNpcDao = Dao<MapNpc, MapNpcDto, int>();
            PortalDao = Dao<Portal, PortalDto, int>();
            ShopItemDao = Dao<ShopItem, ShopItemDto, int>();
            PenaltyLogDao = Dao<PenaltyLog, PenaltyLogDto, int>();
            CharacterSkillDao = Dao<CharacterSkill, CharacterSkillDto, Guid>();
            QuicklistEntryDao = Dao<QuicklistEntry, QuicklistEntryDto, Guid>();
            CompletedTimeSpaceDao = Dao<CompletedTimeSpace, CompletedTimeSpaceDto, Guid>();
            TimeSpaceRecordDao = Dao<TimeSpaceRecord, TimeSpaceRecordDto, Guid>();
            CharacterFishDao = Dao<CharacterFish, CharacterFishDto, Guid>();
            FactionWarSideDao = Dao<FactionWarSide, FactionWarSideDto, Guid>();
            BaseCampDao = Dao<BaseCamp, BaseCampDto, Guid>();
            Act4RaidWinDao = Dao<Act4RaidWin, Act4RaidWinDto, Guid>();
            RaidHelpDao = Dao<RaidHelp, RaidHelpDto, Guid>();
            RaidWinDao = Dao<RaidWin, RaidWinDto, Guid>();
            EquipmentOptionDao = Dao<EquipmentOption, EquipmentOptionDto, Guid>();
            MailDao = Dao<Mail, MailDto, long>();
            CharacterRankingDao = Dao<CharacterRanking, CharacterRankingDto, long>();
            CharacterRankingPlaceDao = Dao<CharacterRankingPlace, CharacterRankingPlaceDto, long>();
            BazaarItemDao = Dao<BazaarItem, BazaarItemDto, long>();
            MallDeliveryDao = Dao<MallDelivery, MallDeliveryDto, Guid>();
            PlayerActionLogDao = Dao<PlayerActionLog, PlayerActionLogDto, long>();
            Dao<I18NQuest, I18NQuestDto, int>();
            Dao<I18NNpcMonsterTalk, I18NNpcMonsterTalkDto, int>();
            Dao<I18NNpcMonster, I18NNpcMonsterDto, int>();

            Fixture.Inject(ItemList);
            Fixture.Inject(Ladders);
            Fixture.UseReal<IItemCatalog, ItemCatalog>();
            // One instance, as on a channel, so whoever asks sees every lobby.
            Fixture.Inject<GameObject.Services.LobbyService.ISignUpService>(new GameObject.Services.LobbyService.SignUpService());
            Fixture.UseReal<GameObject.Services.EngagementService.IEngagementService, GameObject.Services.EngagementService.EngagementService>();
            Fixture.UseReal<GameObject.Services.BattleService.ILastingEffectService, GameObject.Services.BattleService.LastingEffectService>();
            Fixture.UseReal<GameObject.Services.BattleService.IHeldEffectService, GameObject.Services.BattleService.HeldEffectService>();
            Fixture.UseReal<GameObject.Services.BattleService.ICastTermsService, GameObject.Services.BattleService.CastTermsService>();
            Fixture.UseReal<GameObject.Services.MateService.ITeamPresenceService, GameObject.Services.MateService.TeamPresenceService>();
            Fixture.UseReal<GameObject.Services.BattleService.INpcMonsterCatalog, GameObject.Services.BattleService.NpcMonsterCatalog>();
            Fixture.UseReal<GameObject.Services.FishingService.IFishingCatalog, GameObject.Services.FishingService.FishingCatalog>();
            Fixture.UseReal<GameObject.Services.FishingService.IFishingService, GameObject.Services.FishingService.FishingService>();
            Fixture.UseReal<GameObject.Services.QuestService.IQuestCatalog, GameObject.Services.QuestService.QuestCatalog>();
            Fixture.UseReal<GameObject.Services.SkillService.ISkillCatalog, GameObject.Services.SkillService.SkillCatalog>();
            Fixture.Inject(new List<MountMapSpeedDto>());
            Fixture.Inject(new List<NpcTalkDto>());
            Fixture.UseReal<GameObject.Services.ShopService.IShopNameService, GameObject.Services.ShopService.ShopNameService>();
            Fixture.Inject(new List<EquipmentSetDto>());
            Fixture.Inject(new List<EquipmentSetPieceDto>());
            Fixture.Inject(new List<ActPartDto>());
            Fixture.Inject(new List<InstantCombatPrizeRequirementDto>());
            Fixture.UseReal<GameObject.Services.ActProgressService.IActProgressService, GameObject.Services.ActProgressService.ActProgressService>();
            Fixture.Inject<GameObject.Services.ScriptedInstanceService.IMonsterLevelService>(new GameObject.Services.ScriptedInstanceService.MonsterLevelService(
                new Algorithm.MonsterStatService.MonsterStatService(new Algorithm.MateHpService.MateHpService(), new Algorithm.MateMpService.MateMpService()),
                new Algorithm.MateHpService.MateHpService()));
            Fixture.UseReal<GameObject.Services.ScriptedInstanceService.ITimeSpaceRunHostProvider, GameObject.Services.ScriptedInstanceService.TimeSpaceRunHostProvider>();
            Fixture.Inject(new List<HairStyleDyeDto>());
            Fixture.Inject(new List<ItemSummonDto>());
            Fixture.Inject(new List<SkillSummonDto>());
            Fixture.Inject(new List<SpecialistGaugeDto>());
            Fixture.Inject(new List<SpecialistGaugeTierDto>());
            Fixture.Inject(new List<TrainedSpecialistDto>());
            Fixture.UseReal<GameObject.Services.SpecialistGaugeService.ISpecialistGaugeService, GameObject.Services.SpecialistGaugeService.SpecialistGaugeService>();
            Fixture.Inject(new List<CostumeMorphDto>());
            Fixture.Inject(new List<ItemTargetMonsterDto>());
            Fixture.Inject(new List<TeamBlessingDto>());
            Fixture.Inject(new List<TeamBlessingMemberDto>());
            Fixture.Inject(MapSpots);
            Fixture.UseReal<IMapSpotCatalog, MapSpotCatalog>();
            Fixture.Inject(ServicePrices);
            Fixture.UseReal<IServicePriceCatalog, ServicePriceCatalog>();
            Fixture.Inject(ShopTypeServices);
            Fixture.Inject<INpcServiceCatalog>(NpcServiceCatalog);
            Fixture.UseReal<IItemGenerationService, ItemGenerationService>();
            Fixture.UseReal<GameObject.Services.ExperienceService.ILevelService, GameObject.Services.ExperienceService.LevelService>();
            Fixture.UseReal<GameObject.Services.PlayerRefreshService.IPlayerRefreshService, GameObject.Services.PlayerRefreshService.PlayerRefreshService>();
            Fixture.UseReal<GameObject.Services.CharacterService.IClassChangeService, GameObject.Services.CharacterService.ClassChangeService>();
            Fixture.UseReal<GameObject.Services.ShopService.IShopPurchaseService, GameObject.Services.ShopService.ShopPurchaseService>();
            Fixture.UseReal<GameObject.Services.ShellOptionService.IShellOptionService, GameObject.Services.ShellOptionService.ShellOptionService>();
            Fixture.UseReal<GameObject.Services.TransferService.ITransferService, GameObject.Services.TransferService.TransferService>();
            Fixture.UseReal<IInventoryService, InventoryService>();
            Fixture.UseReal<IInventoryMoveService, InventoryMoveService>();
            Fixture.UseReal<IBagTransferService, BagTransferService>();
            Fixture.UseReal<GameObject.Services.BoxService.IBoxRollService, GameObject.Services.BoxService.BoxRollService>();
            Fixture.UseReal<GameObject.Services.ExperienceService.IExperienceBonusService, GameObject.Services.ExperienceService.ExperienceBonusService>();
            Fixture.UseReal<INpcDialogService, NpcDialogService>();
            Fixture.Inject<Algorithm.RuneCarvingService.IRuneCarvingService>(new Algorithm.RuneCarvingService.RuneCarvingService());
            Fixture.UseReal<GameObject.Services.RuneService.IRuneEffectService, GameObject.Services.RuneService.RuneEffectService>();
            Fixture.Inject<Algorithm.ShellUpgradeService.IShellUpgradeService>(new Algorithm.ShellUpgradeService.ShellUpgradeService());
            Fixture.UseReal<GameObject.Services.ShellUpgradeOptionService.IShellUpgradeOptionService, GameObject.Services.ShellUpgradeOptionService.ShellUpgradeOptionService>();
            Fixture.UseReal<GameObject.Services.RuneService.IRunePowerService, GameObject.Services.RuneService.RunePowerService>();
            // One instance, as on a channel, so a penalty given by a command is seen by the next reward.
            Fixture.Inject<GameObject.Services.PenaltyService.IPenaltyService>(Fixture.Create<GameObject.Services.PenaltyService.PenaltyService>());
            Fixture.UseReal<GameObject.Services.CharacterService.ICharacterLoadService, GameObject.Services.CharacterService.CharacterLoadService>();
            // Every stored piece of a character, built when asked for so a DAO frozen later still reaches it.
            Fixture.Register<IEnumerable<GameObject.Services.CharacterService.Parts.ICharacterPart>>(() =>
                typeof(GameObject.Services.CharacterService.Parts.ICharacterPart).Assembly.GetTypes()
                    .Where(t => t is { IsClass: true, IsAbstract: false }
                        && typeof(GameObject.Services.CharacterService.Parts.ICharacterPart).IsAssignableFrom(t))
                    .Select(t => (GameObject.Services.CharacterService.Parts.ICharacterPart)new SpecimenContext(Fixture).Resolve(t))
                    .ToList());
            // Every part of a map arrival, built when asked for so a service injected later still reaches it.
            Fixture.Register<IEnumerable<GameObject.Services.MapChangeService.Arrival.IMapArrivalStep>>(() =>
                typeof(GameObject.Services.MapChangeService.Arrival.IMapArrivalStep).Assembly.GetTypes()
                    .Where(t => t is { IsClass: true, IsAbstract: false }
                        && typeof(GameObject.Services.MapChangeService.Arrival.IMapArrivalStep).IsAssignableFrom(t))
                    .Select(t => (GameObject.Services.MapChangeService.Arrival.IMapArrivalStep)new SpecimenContext(Fixture).Resolve(t))
                    .ToList());
            Fixture.Register<IEnumerable<GameObject.Services.ScriptedInstanceService.Verbs.IScriptVerbHandler>>(() =>
                typeof(GameObject.Services.ScriptedInstanceService.Verbs.IScriptVerbHandler).Assembly.GetTypes()
                    .Where(t => t is { IsClass: true, IsAbstract: false }
                        && typeof(GameObject.Services.ScriptedInstanceService.Verbs.IScriptVerbHandler).IsAssignableFrom(t))
                    .Select(t => (GameObject.Services.ScriptedInstanceService.Verbs.IScriptVerbHandler)new SpecimenContext(Fixture).Resolve(t))
                    .ToList());
            Fixture.UseReal<GameObject.Services.ScriptedInstanceService.Verbs.IScriptVerbCatalog, GameObject.Services.ScriptedInstanceService.Verbs.ScriptVerbCatalog>();
            Fixture.UseReal<GameObject.Services.BattleService.MonsterBehaviours.IMonsterTargetResolver, GameObject.Services.BattleService.MonsterBehaviours.MonsterTargetResolver>();
            Fixture.UseReal<GameObject.Services.MateService.IMateStrikeService, GameObject.Services.MateService.MateStrikeService>();
            Fixture.UseReal<GameObject.Services.BattleService.MonsterBehaviours.IChasePathService, GameObject.Services.BattleService.MonsterBehaviours.ChasePathService>();
            // Every AI behaviour, built when asked for so a service injected later still reaches it.
            Fixture.Register<IEnumerable<GameObject.Services.BattleService.MonsterBehaviours.IMonsterBehaviour>>(() =>
                typeof(GameObject.Services.BattleService.MonsterBehaviours.IMonsterBehaviour).Assembly.GetTypes()
                    .Where(t => t is { IsClass: true, IsAbstract: false }
                        && typeof(GameObject.Services.BattleService.MonsterBehaviours.IMonsterBehaviour).IsAssignableFrom(t))
                    .Select(t => (GameObject.Services.BattleService.MonsterBehaviours.IMonsterBehaviour)new SpecimenContext(Fixture).Resolve(t))
                    .ToList());
            Fixture.UseReal<GameObject.Services.BattleService.KillRewards.IKillExperienceService, GameObject.Services.BattleService.KillRewards.KillExperienceService>();
            Fixture.UseReal<GameObject.Services.BattleService.KillRewards.ILootBonusService, GameObject.Services.BattleService.KillRewards.LootBonusService>();
            Fixture.Register<IEnumerable<GameObject.Services.BattleService.StandingCards.IStandingCardRule>>(() =>
                typeof(GameObject.Services.BattleService.StandingCards.IStandingCardRule).Assembly.GetTypes()
                    .Where(t => t is { IsClass: true, IsAbstract: false }
                        && typeof(GameObject.Services.BattleService.StandingCards.IStandingCardRule).IsAssignableFrom(t))
                    .Select(t => (GameObject.Services.BattleService.StandingCards.IStandingCardRule)new SpecimenContext(Fixture).Resolve(t))
                    .ToList());
            Fixture.Register<IEnumerable<GameObject.Services.BattleService.KillRewards.IKillLoot>>(() =>
                typeof(GameObject.Services.BattleService.KillRewards.IKillLoot).Assembly.GetTypes()
                    .Where(t => t is { IsClass: true, IsAbstract: false }
                        && typeof(GameObject.Services.BattleService.KillRewards.IKillLoot).IsAssignableFrom(t))
                    .Select(t => (GameObject.Services.BattleService.KillRewards.IKillLoot)new SpecimenContext(Fixture).Resolve(t))
                    .ToList());
            Fixture.UseReal<GameObject.Services.QuestService.Rewards.IQuestGoldService, GameObject.Services.QuestService.Rewards.QuestGoldService>();
            Fixture.UseReal<GameObject.Services.QuestService.Rewards.IQuestItemRewardService, GameObject.Services.QuestService.Rewards.QuestItemRewardService>();
            Fixture.Register<IEnumerable<GameObject.Services.QuestService.Rewards.IQuestReward>>(() =>
                typeof(GameObject.Services.QuestService.Rewards.IQuestReward).Assembly.GetTypes()
                    .Where(t => t is { IsClass: true, IsAbstract: false }
                        && typeof(GameObject.Services.QuestService.Rewards.IQuestReward).IsAssignableFrom(t))
                    .Select(t => (GameObject.Services.QuestService.Rewards.IQuestReward)new SpecimenContext(Fixture).Resolve(t))
                    .ToList());
            Fixture.Register<IEnumerable<GameObject.Services.EventService.IScheduledEvent>>(() =>
                typeof(GameObject.Services.EventService.IScheduledEvent).Assembly.GetTypes()
                    .Where(t => t is { IsClass: true, IsAbstract: false }
                        && typeof(GameObject.Services.EventService.IScheduledEvent).IsAssignableFrom(t))
                    .Select(t => (GameObject.Services.EventService.IScheduledEvent)new SpecimenContext(Fixture).Resolve(t))
                    .ToList());
            Fixture.UseReal<GameObject.Services.CharacterService.ICharacterCreationService, GameObject.Services.CharacterService.CharacterCreationService>();
            Fixture.UseReal<GameObject.Services.MailService.IParcelPostService, GameObject.Services.MailService.ParcelPostService>();
            Fixture.UseReal<IItemDeliveryService, ItemDeliveryService>();
            Fixture.UseReal<GameObject.Services.BazaarService.IBazaarListingService, GameObject.Services.BazaarService.BazaarListingService>();
            Fixture.UseReal<GameObject.Services.BazaarService.IBazaarRegisterService, GameObject.Services.BazaarService.BazaarRegisterService>();
            Fixture.UseReal<GameObject.Services.BazaarService.IBazaarPurchaseService, GameObject.Services.BazaarService.BazaarPurchaseService>();
            Fixture.UseReal<GameObject.Services.BazaarService.IBazaarClaimService, GameObject.Services.BazaarService.BazaarClaimService>();
            Fixture.UseReal<GameObject.Services.BazaarService.IBazaarListService, GameObject.Services.BazaarService.BazaarListService>();
            Fixture.UseReal<GameObject.Services.BazaarService.IBazaarListingInfoService, GameObject.Services.BazaarService.BazaarListingInfoService>();
            Fixture.UseReal<GameObject.Services.FriendService.IFriendRequestService, GameObject.Services.FriendService.FriendRequestService>();
            Fixture.UseReal<GameObject.Services.FriendService.IFriendListService, GameObject.Services.FriendService.FriendListService>();
            Fixture.UseReal<GameObject.Services.FriendService.IFriendStatusService, GameObject.Services.FriendService.FriendStatusService>();
            Fixture.UseReal<GameObject.Services.BlackListService.IBlacklistRequestService, GameObject.Services.BlackListService.BlacklistRequestService>();
            Fixture.UseReal<GameObject.Services.CharacterService.ICharacterListService, GameObject.Services.CharacterService.CharacterListService>();
            Fixture.UseReal<GameObject.Services.CharacterService.ICharacterSelectionService, GameObject.Services.CharacterService.CharacterSelectionService>();
            Fixture.UseReal<GameObject.Services.InventoryService.IItemUseService, GameObject.Services.InventoryService.ItemUseService>();
            Fixture.UseReal<GameObject.Services.MinilandService.IMinilandObjectService, GameObject.Services.MinilandService.MinilandObjectService>();
            Fixture.UseReal<GameObject.Services.ShopService.IShopOpeningService, GameObject.Services.ShopService.ShopOpeningService>();
            Fixture.UseReal<GameObject.Services.MateService.IPartnerSkillCatalog, GameObject.Services.MateService.PartnerSkillCatalog>();
            Fixture.Freeze<Mock<IMinilandService>>()
                .Setup(s => s.GetMinilandPortals(It.IsAny<long>())).Returns(new List<GameObject.Map.Portal>());

            MapItemProvider = Fixture.Create<MapItemGenerationService>();
            Fixture.Inject<IMapItemGenerationService>(MapItemProvider);
            MapInstanceRegistry = Fixture.Create<MapInstanceRegistry>();
            Fixture.Inject<IMapInstanceRegistry>(MapInstanceRegistry);
            MapInstanceAccessorService = Fixture.Create<MapInstanceAccessorService>();
            Fixture.Inject<IMapInstanceAccessorService>(MapInstanceAccessorService);
            MapChangeService = Fixture.Create<MapChangeService>();
            Fixture.Inject<IMapChangeService>(MapChangeService);
            Fixture.Inject(_maps);
            MapInstanceGeneratorService = Fixture.Create<MapInstanceGeneratorService>();
            Fixture.Inject<IMapInstanceGeneratorService>(MapInstanceGeneratorService);
            Fixture.UseReal<GameObject.Services.MapEntryService.IMapEntryService, GameObject.Services.MapEntryService.MapEntryService>();
        }

        public static Task<TestWorld> CreateAsync() => CreateAsync(new DbContextOptionsBuilder<NosCoreContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options, false, ownsDatabase: true);

        // The world's maps, items and NPC are stored first so that rows pointing at them pass the
        // database's foreign keys.
        public static Task<TestWorld> CreateAsync(PostgresDatabase database) => CreateAsync(database.Options, true, ownsDatabase: false);

        private static async Task<TestWorld> CreateAsync(DbContextOptions<NosCoreContext> options, bool storesStaticData, bool ownsDatabase)
        {
            var world = new TestWorld(options) { _ownsDatabase = ownsDatabase };
            CreatedInTest.Value?.Add(world);
            if (storesStaticData)
            {
                await world.StoreStaticDataAsync();
            }

            await world.MapNpcDao.TryInsertOrUpdateAsync(new MapNpcDto()).OrThrowAsync();
            await world.MapInstanceGeneratorService.InitializeAsync();
            await world.MapInstanceGeneratorService.AddMapInstanceAsync(new MapInstance((Map)world._maps[2], world.MinilandId, false,
                MapInstanceType.NormalInstance, NullLogger<MapInstance>.Instance, world.LogLanguageLocalizer, world.Clock,
                world.MapChangeService, world.SessionGroupFactory, world.SessionRegistry));
            return world;
        }

        private async Task StoreStaticDataAsync()
        {
            await using var context = DbContextBuilder();
            context.Set<Database.Entities.Map>().AddRange(_maps.Select(m => new Database.Entities.Map
            {
                MapId = m.MapId, Name = m.NameI18NKey, ShopAllowed = m.ShopAllowed, Data = m.Data
            }));
            context.Set<Database.Entities.NpcMonster>().Add(new Database.Entities.NpcMonster { NpcMonsterVNum = 0, Name = "testNpc" });
            context.Set<Database.Entities.Item>().AddRange(ItemList.Select(i => new Database.Entities.Item
            {
                VNum = i.VNum, Name = "testItem" + i.VNum
            }));
            await context.SaveChangesAsync();
        }

        public static void BeginTest() => CreatedInTest.Value = [];

        public static async Task EndTestAsync()
        {
            var worlds = CreatedInTest.Value;
            CreatedInTest.Value = null;
            // Work the test left running can still see this list, so it must not keep the worlds.
            List<Exception>? failures = null;
            while (worlds?.TryTake(out var world) == true)
            {
                try
                {
                    await world.DisposeAsync();
                }
                catch (Exception e)
                {
                    (failures ??= []).Add(e);
                }
            }

            if (failures != null)
            {
                throw new AggregateException(failures);
            }
        }

        public async ValueTask DisposeAsync()
        {
            _packetLimiter.Dispose();
            while (_sessions.TryTake(out var session))
            {
                NetworkClientRegistry.Unregister(session);
            }

            try
            {
                foreach (var mapInstance in MapInstanceRegistry.GetAll().ToList())
                {
                    await mapInstance.DisposeAsync();
                }
            }
            finally
            {
                if (_ownsDatabase)
                {
                    await using var context = DbContextBuilder();
                    await context.Database.EnsureDeletedAsync();
                }
            }
        }

        public NosCoreFixture Fixture { get; }

        public T Create<T>() => Fixture.Create<T>();

        public IInventoryService InventoryService => Fixture.Create<IInventoryService>();

        public IInventoryMoveService InventoryMoves => Fixture.Create<IInventoryMoveService>();

        /// <summary>
        /// Freezes <typeparamref name="T"/>. A frozen <c>Mock&lt;IDep&gt;</c> also replaces whatever the world
        /// had registered for <c>IDep</c>, such as its clock or session registry.
        /// </summary>
        public T Freeze<T>()
        {
            var frozen = Fixture.Freeze<T>();
            if (frozen is Mock mock)
            {
                InjectMethod.MakeGenericMethod(mock.GetType().GetGenericArguments()[0])
                    .Invoke(null, new object[] { Fixture, mock.Object });
            }

            return frozen;
        }

        private static readonly System.Reflection.MethodInfo InjectMethod =
            typeof(FixtureRegistrar).GetMethod(nameof(FixtureRegistrar.Inject))
            ?? throw new InvalidOperationException("FixtureRegistrar.Inject is missing.");

        public void Inject<T>(T instance) where T : class => Fixture.Inject(instance);

        public TestWorld UseReal<TService, TImplementation>() where TImplementation : TService
        {
            Fixture.UseReal<TService, TImplementation>();
            return this;
        }

        public TestClock Clock { get; }

        public Mock<GameObject.Services.BattleService.IRandomProvider> Random { get; }
        public SessionRegistry SessionRegistry { get; }
        public IOptions<WorldConfiguration> WorldConfiguration { get; }
        public ILogLanguageLocalizer<LogLanguageKey> LogLanguageLocalizer { get; }
        public IGameLanguageLocalizer GameLanguageLocalizer { get; }
        public ISessionGroupFactory SessionGroupFactory { get; }
        public IHeuristic DistanceCalculator { get; }

        public Mock<IPubSubHub> PubSubHub { get; }
        public Mock<IChannelHub> ChannelHub { get; }
        public Mock<IFriendHub> FriendHub { get; }
        public Mock<IBlacklistHub> BlacklistHub { get; }
        public Mock<IPlayerActionLogService> ActionLog { get; }

        private readonly PacketLimiter _packetLimiter = new(Options.Create(new PacketLimitConfiguration()));

        public IReadOnlyList<(long CharacterId, PlayerAction Action)> RecordedActions() => ActionLog.Invocations
            .Where(i => i.Method.Name == nameof(IPlayerActionLogService.Record))
            .Select(i => (i.Arguments[0] is GameObject.Ecs.PlayerComponentBundle character ? character.CharacterId : 0,
                i.Arguments[1] as PlayerAction ?? throw new InvalidOperationException("A recorded action is missing.")))
            .ToList();

        public Func<DbContext> DbContextBuilder { get; }
        public IDao<AccountDto, long> AccountDao { get; }
        public IDao<CharacterDto, long> CharacterDao { get; }
        public IDao<CharacterRelationDto, Guid> CharacterRelationDao { get; }
        public IDao<MateDto, long> MateDao { get; }
        public IDao<MinilandDto, Guid> MinilandDao { get; }
        public IDao<MinilandObjectDto, Guid> MinilandObjectDao { get; }
        public IDao<IItemInstanceDto?, Guid> ItemInstanceDao { get; }
        public IDao<InventoryItemInstanceDto, Guid> InventoryItemInstanceDao { get; }
        public IDao<StaticBonusDto, long> StaticBonusDao { get; }
        public IDao<MapMonsterDto, int> MapMonsterDao { get; }
        public IDao<MapNpcDto, int> MapNpcDao { get; }
        public IDao<PortalDto, int> PortalDao { get; }
        public IDao<ShopItemDto, int> ShopItemDao { get; }
        public IDao<PenaltyLogDto, int> PenaltyLogDao { get; }
        public IDao<CharacterSkillDto, Guid> CharacterSkillDao { get; }
        public IDao<QuicklistEntryDto, Guid> QuicklistEntryDao { get; }
        public IDao<CompletedTimeSpaceDto, Guid> CompletedTimeSpaceDao { get; }
        public IDao<MallDeliveryDto, Guid> MallDeliveryDao { get; }
        public IDao<PlayerActionLogDto, long> PlayerActionLogDao { get; }
        public IDao<TimeSpaceRecordDto, Guid> TimeSpaceRecordDao { get; }

        public IDao<CharacterFishDto, Guid> CharacterFishDao { get; }
        public IDao<FactionWarSideDto, Guid> FactionWarSideDao { get; }
        public IDao<BaseCampDto, Guid> BaseCampDao { get; }
        public IDao<Act4RaidWinDto, Guid> Act4RaidWinDao { get; }
        public IDao<RaidHelpDto, Guid> RaidHelpDao { get; }

        public IDao<RaidWinDto, Guid> RaidWinDao { get; }
        public IDao<EquipmentOptionDto, Guid> EquipmentOptionDao { get; }
        public IDao<MailDto, long> MailDao { get; }
        public IDao<CharacterRankingDto, long> CharacterRankingDao { get; }
        public IDao<CharacterRankingPlaceDto, long> CharacterRankingPlaceDao { get; }
        public IDao<BazaarItemDto, long> BazaarItemDao { get; }

        public List<ItemDto> ItemList { get; } = new()
        {
            new Item { Type = NoscorePocketType.Main, VNum = 1012, IsDroppable = true, Material = MaterialType.SeedOfPower },
            new Item { Type = NoscorePocketType.Main, VNum = 1013 },
            new Item { Type = NoscorePocketType.Main, VNum = 1014, ItemType = ItemType.Production, Effect = ItemEffectType.OpenProduction },
            new Item { Type = NoscorePocketType.Etc, VNum = 1015 },
            new Item { Type = NoscorePocketType.Main, VNum = 1258, ItemType = ItemType.Quest1 },
            new Item { Type = NoscorePocketType.Main, VNum = 1113, ItemType = ItemType.Map },
            new Item { Type = NoscorePocketType.Equipment, VNum = 1, ItemType = ItemType.Weapon },
            new Item { Type = NoscorePocketType.Equipment, VNum = 4194, ItemType = ItemType.Box, ItemSubType = 5 },
            new Item { Type = NoscorePocketType.Equipment, VNum = 2, EquipmentSlot = EquipmentType.Fairy, Element = ElementType.Water },
            new Item { Type = NoscorePocketType.Equipment, VNum = 912, ItemType = ItemType.Specialist, ReputationMinimum = 2, Element = ElementType.Fire },
            new Item { Type = NoscorePocketType.Equipment, VNum = 924, ItemType = ItemType.Fashion },
            new Item
            {
                Type = NoscorePocketType.Main, VNum = 1078, ItemType = ItemType.Special,
                Effect = ItemEffectType.DroppedSpRecharger, EffectValue = 10_000, WaitDelay = 5_000
            }
        };

        public LadderCatalog Ladders { get; } = new(ClientLadders.ReputationLevels(), ClientLadders.DignityLevels());

        public Guid MinilandId { get; } = Guid.NewGuid();
        public MapItemGenerationService MapItemProvider { get; }
        public MapInstanceRegistry MapInstanceRegistry { get; }
        public MapInstanceAccessorService MapInstanceAccessorService { get; }
        public MapChangeService MapChangeService { get; }
        public MapInstanceGeneratorService MapInstanceGeneratorService { get; }

        public MapInstance GetBaseMap(short mapId) => MapInstanceAccessorService.GetBaseMapById(mapId)
            ?? throw new InvalidOperationException($"Map {mapId} is not loaded.");

        public MapInstance GetMap(Guid mapInstanceId) => MapInstanceAccessorService.GetMapInstance(mapInstanceId)
            ?? throw new InvalidOperationException($"Map instance {mapInstanceId} is not loaded.");

        public IItemGenerationService GenerateItemProvider() => Create<ItemGenerationService>();

        /// <summary>A standing monster, on the test map unless another is given, for tests that need a real fighter.</summary>
        public MonsterComponentBundle SpawnMonster(int hp = 100, short x = 1, short y = 1, MapInstance? map = null, int maxHp = 100)
        {
            var monster = (map ?? GetBaseMap(TestMapId)).SpawnMonster(
                new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = Math.Max(hp, maxHp), MaxMp = 100, Level = 1 }, x, y, isMoving: false);
            monster.Hp = hp;
            monster.IsAlive = hp > 0;
            return monster;
        }

        public NpcComponentBundle SpawnNpc(short x = 1, short y = 1, MapInstance? map = null) =>
            (map ?? GetBaseMap(TestMapId)).PlaceNpc(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100, MaxMp = 100, Level = 1 }, x, y);

        /// <summary>An item generator over <paramref name="items"/> instead of <see cref="ItemList"/>.</summary>
        public ItemGenerationService CreateItemGenerator(List<ItemDto> items) => CreateItemGenerator(new ItemCatalog(items));

        public ItemGenerationService CreateItemGenerator(IItemCatalog catalog) =>
            new(catalog, NullLoggerFactory.Instance, LogLanguageLocalizer, new Algorithm.RarityPointService.RarityPointService(),
                new GameObject.Services.BattleService.RandomProvider(), [], Create<GameObject.Services.ShellOptionService.IChampionOptionService>());

        public NpcDialogService NpcDialogService => Create<NpcDialogService>();

        public GameObject.Services.ScriptedInstanceService.TimeSpaceRunHost CreateTimeSpaceRunHost(
            GameObject.Services.ScriptedInstanceService.ScriptedInstance entrance)
        {
            Inject(entrance);
            return Create<GameObject.Services.ScriptedInstanceService.TimeSpaceRunHost>();
        }

        // A copy of a base map whose life runs none of the map ticks, for a test that drives a system itself.
        public async Task<MapInstance> CreateIdleMapAsync(short mapId)
        {
            var map = new MapInstance((Map)_maps.Single(m => m.MapId == mapId), Guid.NewGuid(), false,
                MapInstanceType.NormalInstance, NullLogger<MapInstance>.Instance, LogLanguageLocalizer, Clock,
                MapChangeService, SessionGroupFactory, SessionRegistry);
            await MapInstanceGeneratorService.AddMapInstanceAsync(map, false);
            return map;
        }

        // A walkable 4x4 time-space room.
        public MapInstance CreateTimeSpaceRoom(short mapId = 2004) =>
            MapInstanceGeneratorService.CreateMapInstance(
                new Map { MapId = mapId, NameI18NKey = "instanceRoom", Data = [4, 0, 4, 0, .. new byte[16]] },
                Guid.NewGuid(), false, MapInstanceType.TimeSpaceInstance);

        public GameObject.Services.ScriptedInstanceService.ScriptedInstanceRun CreateInstanceRun(
            GameObject.Services.ScriptedInstanceService.IInstanceRunHost host, Instances.Abstractions.IInstanceScript script,
            IReadOnlyDictionary<int, MapInstance> rooms, GameObject.Services.BattleService.INpcMonsterCatalog? npcMonsters = null) =>
            new(host, script, rooms, npcMonsters ?? new GameObject.Services.BattleService.NpcMonsterCatalog([]),
                new GameObject.Services.BattleService.RandomProvider(), Clock, SessionRegistry,
                Create<GameObject.Services.BattleService.AggroService>(), Create<ItemThrowService>(), NullLogger.Instance,
                LogLanguageLocalizer, GameLanguageLocalizer, TimeSpan.FromSeconds(30), ScriptVerbs);

        public const byte UpgraderShopType = 3;

        public const byte AlchemistShopType = 7;

        public const byte ArchaeologistShopType = 31;

        public const byte ProtectionScrollShopType = 26;

        public List<ShopTypeServiceDto> ShopTypeServices { get; } =
        [
            new() { ShopTypeServiceId = 1, ShopType = UpgraderShopType, Service = NpcService.EquipmentUpgrade },
            new() { ShopTypeServiceId = 2, ShopType = AlchemistShopType, Service = NpcService.ResistanceSum },
            new() { ShopTypeServiceId = 3, ShopType = AlchemistShopType, Service = NpcService.SpecialistCardUpgrade },
            new() { ShopTypeServiceId = 4, ShopType = AlchemistShopType, Service = NpcService.SpecialistCardPerfection },
            new() { ShopTypeServiceId = 5, ShopType = ArchaeologistShopType, Service = NpcService.RelictExamination },
            new() { ShopTypeServiceId = 6, ShopType = ProtectionScrollShopType, Service = NpcService.ProtectedEquipmentUpgrade },
            new() { ShopTypeServiceId = 7, ShopType = ProtectionScrollShopType, Service = NpcService.ProtectedEquipmentRarify },
        ];

        public NpcServiceCatalog NpcServiceCatalog => new(ShopTypeServices);

        // Every script verb's real handler, for a test that builds a ScriptedInstanceRun itself.
        public GameObject.Services.ScriptedInstanceService.Verbs.IScriptVerbCatalog ScriptVerbs =>
            Fixture.Create<GameObject.Services.ScriptedInstanceService.Verbs.IScriptVerbCatalog>();

        public List<MapSpotDto> MapSpots { get; } =
        [
            new() { MapSpotType = MapSpotType.Act4ShipLandingAngel, MapId = 130, MapX = 10, MapY = 36, Size = 5 },
            new() { MapSpotType = MapSpotType.Act4ShipLandingDemon, MapId = 131, MapX = 10, MapY = 36, Size = 5 },
            new() { MapSpotType = MapSpotType.Act4RaidGate, MapId = 134, MapX = 139, MapY = 99 },
            new() { MapSpotType = MapSpotType.Act4RaidReturn, MapId = 134, MapX = 139, MapY = 100 },
            new() { MapSpotType = MapSpotType.Act4GuardianAngel, MapId = 132, MapX = 114, MapY = 92 },
            new() { MapSpotType = MapSpotType.Act4GuardianDemon, MapId = 133, MapX = 20, MapY = 95 },
            new() { MapSpotType = MapSpotType.Act5ShipLanding, MapId = 170, MapX = 127, MapY = 47, Size = 3 },
            new() { MapSpotType = MapSpotType.MoritiusShipLanding, MapId = 2631, MapX = 7, MapY = 46 },
            new() { MapSpotType = MapSpotType.MinilandArrival, MapId = MinilandMapId, MapX = 5, MapY = 8 },
        ];

        public MapSpotDto Spot(MapSpotType type) => MapSpots.Single(s => s.MapSpotType == type);

        public List<ServicePriceDto> ServicePrices { get; } =
        [
            new() { ServicePriceType = ServicePriceType.FamilyCreation, Gold = 200000 },
            new() { ServicePriceType = ServicePriceType.Act4Ship, Gold = 50000 },
            new() { ServicePriceType = ServicePriceType.IndividualArenaEntry, Gold = 500 },
            new() { ServicePriceType = ServicePriceType.FamilyArenaEntry, Gold = 1000 },
            new() { ServicePriceType = ServicePriceType.ArenaRevival, Gold = 100 },
            new() { ServicePriceType = ServicePriceType.Revival, SeedsOfPower = 10 },
            new() { ServicePriceType = ServicePriceType.MateRevival, SeedsOfPower = 5 },
            new() { ServicePriceType = ServicePriceType.TimeSpaceGiveUp, SeedsOfPower = 5 },
        ];

        public GroupLootService GroupLootService => Create<GroupLootService>();

        // The returned service is also what World.Create<T>() hands out as IMinilandService from then on.
        public GameObject.Services.MinilandService.MinilandService CreateMinilandService()
        {
            Inject<IMinilandRegistry>(Create<MinilandRegistry>());
            var service = Create<GameObject.Services.MinilandService.MinilandService>();
            Inject<IMinilandService>(service);
            return service;
        }

        public async Task SeedMinilandAsync(ClientSession owner)
        {
            await MinilandDao.TryInsertOrUpdateAsync(new MinilandDto { OwnerId = owner.Character.CharacterId }).OrThrowAsync();
            await SeedMinilandEntrancesAsync();
        }

        public async Task<GameObject.Services.MinilandService.MinilandService> OpenMinilandAsync(ClientSession owner)
        {
            await SeedMinilandAsync(owner);
            var service = CreateMinilandService();
            var miniland = await service.InitializeAsync(owner.Character, MapInstanceGeneratorService);
            owner.Character.MapInstance = GetMap(miniland.MapInstanceId);
            return service;
        }

        public async Task SeedMinilandEntrancesAsync()
        {
            await PortalDao.TryInsertOrUpdateAsync(new PortalDto
            {
                PortalId = 9001, SourceMapId = 1, SourceX = 48, SourceY = 132,
                DestinationMapId = 20001, DestinationX = 5, DestinationY = 8, Type = PortalType.Miniland,
            }).OrThrowAsync();
            await PortalDao.TryInsertOrUpdateAsync(new PortalDto
            {
                PortalId = 9002, SourceMapId = 145, SourceX = 9, SourceY = 171,
                DestinationMapId = 20001, DestinationX = 5, DestinationY = 8, Type = PortalType.Miniland,
            }).OrThrowAsync();
        }

        public async Task<ClientSession> CreateSessionAsync(List<IPacketHandler>? packetHandlers = null,
            List<ISessionDisconnectHandler>? disconnectHandlers = null, PacketLimiter? packetLimiter = null, bool isLoadingIn = false)
        {
            var id = ++_lastId;
            var account = await AccountDao.TryInsertOrUpdateAsync(new AccountDto
            {
                AccountId = id,
                Name = "AccountTest" + id,
                Password = new Sha512Hasher().Hash("test")
            }).OrThrowAsync();

            var session = Connect(id, packetHandlers, disconnectHandlers, packetLimiter);
            var characterDto = new CharacterDto
            {
                CharacterId = id,
                Name = "TestExistingCharacter" + id,
                Slot = 1,
                AccountId = account.AccountId,
                MapId = 1,
                State = CharacterState.Active,
                Level = 1,
                JobLevel = 1,
                Hp = 100,
                Mp = 100,
                Class = CharacterClassType.Adventurer,
                Gender = GenderType.Male,
                HairStyle = HairStyleType.HairStyleA,
                HairColor = HairColorType.Black,
                MaxMateCount = 10,
                MaxPartnerCount = 3
            };
            await CharacterDao.TryInsertOrUpdateAsync(characterDto).OrThrowAsync();
            session.InitializeAccount(account);
            EnterTheWorld(session, account, characterDto, isLoadingIn);
            return session;
        }

        private void EnterTheWorld(ClientSession session, AccountDto account, CharacterDto characterDto, bool isLoadingIn)
        {
            var mapInstance = GetBaseMap(TestMapId);
            var ecs = mapInstance.EcsWorld;
            var playerEntity = ecs.CreatePlayer(new PlayerSpawn(
                characterDto,
                account,
                null,
                mapInstance.MapInstanceId,
                characterDto.MapX,
                characterDto.MapY,
                (int)new HpService().GetHp(characterDto.Class, characterDto.Level),
                (int)new MpService().GetMp(characterDto.Class, characterDto.Level),
                10));

            var group = new Group(Data.Enumerations.Group.GroupType.Group, SessionGroupFactory);
            ecs.AddComponent(playerEntity, new GameObject.Ecs.Components.PlayerNetworkComponent(session, session.Channel));
            ecs.AddComponent(playerEntity, new GameObject.Ecs.Components.PlayerContextComponent(mapInstance, group, null, Ladders));
            ecs.AddComponent(playerEntity, new GameObject.Ecs.Components.PlayerInventoryComponent(
                new Inventory(),
                new ConcurrentDictionary<short, GameObject.Services.BattleService.CharacterSkill>(),
                new ConcurrentDictionary<Guid, GameObject.Services.QuestService.CharacterQuest>(),
                new ConcurrentDictionary<byte, short>(),
                new List<QuicklistEntryDto>(),
                new List<StaticBonusDto>(),
                new List<TitleDto>(),
                new List<RespawnDto>()));
            ecs.AddComponent(playerEntity, new GameObject.Ecs.Components.PlayerSocialComponent(
                new ConcurrentDictionary<long, GroupInvitation>(),
                Guid.NewGuid(),
                null,
                null,
                new ConcurrentDictionary<long, long>(),
                new ConcurrentDictionary<long, long>(),
                new ConcurrentDictionary<long, Guid>(),
                new ConcurrentDictionary<long, Instant>(),
                null,
                new Dictionary<(InviteType Type, long TargetId), Instant>(),
                new ConcurrentDictionary<long, long>(),
                new ConcurrentDictionary<long, long>(),
                new ConcurrentDictionary<long, bool>()));
            ecs.AddComponent(playerEntity, new GameObject.Ecs.Components.PlayerMatesComponent(
                new ConcurrentDictionary<long, GameObject.Services.MateService.Mate>()));
            session.Life.TryFire(SessionTrigger.SelectCharacter);
            session.SetPlayerEntity(playerEntity, ecs);
            group.JoinGroup(session.Character);
            session.Character.IsChangingMapInstance = false;
            session.Account = account;
            session.Life.TryFire(SessionTrigger.FinishLoading);
            if (!isLoadingIn)
            {
                session.Life.TryFire(SessionTrigger.StartGame);
                session.Life.TryFire(SessionTrigger.ShowMap);
                session.Life.TryFire(SessionTrigger.Arrive);
            }
        }

        // The player of that session comes back on a new connection, which has not signed in yet.
        public ClientSession Reconnect(ClientSession session, List<IPacketHandler>? packetHandlers = null)
        {
            session.ClearPlayerEntity();
            return Connect(session.SessionId, packetHandlers, null);
        }

        // The same, signed in and choosing a character.
        public ClientSession SignInAgain(ClientSession session, List<IPacketHandler>? packetHandlers = null)
        {
            var again = Reconnect(session, packetHandlers);
            again.InitializeAccount(session.Account);
            return again;
        }

        // The player loses that connection and is back in the world on a new one.
        public async Task<ClientSession> LogBackInAsync(ClientSession session, bool isLoadingIn = false)
        {
            var player = session.Character;
            var characterDto = await CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == player.CharacterId).OrThrowAsync();
            var account = session.Account;
            player.World.DestroyEntity(player.Entity);
            var again = SignInAgain(session);
            EnterTheWorld(again, account, characterDto, isLoadingIn);
            return again;
        }

        private ClientSession Connect(int id, List<IPacketHandler>? packetHandlers, List<ISessionDisconnectHandler>? disconnectHandlers,
            PacketLimiter? packetLimiter = null)
        {
            var registry = new PacketHandlerRegistry(packetHandlers ?? new List<IPacketHandler>
            {
                Create<CharNewPacketHandler>(),
                Create<BlInsPackettHandler>(),
                Create<UseItemPacketHandler>(),
                Create<FinsPacketHandler>(),
                Create<FriendInvitePacketHandler>(),
                Create<SelectPacketHandler>(),
                Create<CSkillPacketHandler>(),
                Create<CBuyPacketHandler>(),
                Create<CRegPacketHandler>(),
                Create<CScalcPacketHandler>()
            }, GeneratedPacketMetadata.Instance);
            var session = new ClientSession(
                NullLogger<ClientSession>.Instance,
                registry,
                new Mock<ILogLanguageLocalizer<Networking.Resource.LogLanguageKey>>().Object,
                LogLanguageLocalizer,
                PubSubHub.Object,
                new Mock<NosCore.Networking.Encoding.IEncoder>().Object,
                new WorldPacketHandlingStrategy(NullLogger<WorldPacketHandlingStrategy>.Instance, LogLanguageLocalizer, new NosCore.Networking.SessionRef.SessionRefHolder(),
                    ActionLog.Object, Create<ISerializer>()),
                disconnectHandlers ?? new List<ISessionDisconnectHandler>(),
                SessionRegistry,
                new Mock<GameObject.InterChannelCommunication.Hubs.AuthHub.IAuthHub>().Object,
                packetLimiter ?? _packetLimiter)
            {
                SessionId = id
            };

            var channel = new Mock<IChannel>();
            channel.Setup(s => s.Id).Returns(Guid.NewGuid().ToString());
            session.RegisterChannel(channel.Object);
            _sessions.Add(session);
            SessionWorlds.AddOrUpdate(session, this);
            return session;
        }

        internal static TestWorld Of(ClientSession session) => SessionWorlds.TryGetValue(session, out var world)
            ? world
            : throw new InvalidOperationException("The session was not created by a TestWorld.");

        private IDao<TDto, TPk> Dao<TEntity, TDto, TPk>() where TEntity : class where TPk : struct
        {
            var dao = new Dao<TEntity, TDto, TPk>(NullLogger<Dao<TEntity, TDto, TPk>>.Instance, TestLocalizers.DaoLog, DbContextBuilder, (IDaoMapper<TEntity, TDto>)(object)EntityMapper.Instance);
            Fixture.Inject<IDao<TDto, TPk>>(dao);
            return dao;
        }

        private static MapDto BlankMap(short mapId, string name, bool shopAllowed) => new Map
        {
            MapId = mapId,
            NameI18NKey = name,
            ShopAllowed = shopAllowed,
            AllowsSignposts = mapId == ShopMapId,
            Data = new byte[]
            {
                8, 0, 8, 0,
                0, 0, 0, 0, 0, 0, 0, 0,
                0, 1, 1, 1, 0, 0, 0, 0,
                0, 1, 1, 1, 0, 0, 0, 0,
                0, 1, 1, 1, 0, 0, 0, 0,
                0, 0, 0, 0, 0, 0, 0, 0,
                0, 0, 0, 0, 0, 0, 0, 0,
                0, 0, 0, 0, 0, 0, 0, 0,
                0, 0, 0, 0, 0, 0, 0, 0
            }
        };
    }

    public static class TestWorldSessionExtensions
    {
        public static TestWorld World(this ClientSession session) => TestWorld.Of(session);
    }
}
