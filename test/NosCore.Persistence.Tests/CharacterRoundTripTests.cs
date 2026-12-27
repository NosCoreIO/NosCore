//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Dto;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using NosCore.Database.Mapping;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.FishingService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using Entities = NosCore.Database.Entities;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class CharacterRoundTripTests
    {
        private const short CardId = 1;
        private const short QuestId = 1;
        private const short PetVNum = 0;
        private const short SkillVNum = 20;
        private const short FishVNum = 1012;
        private static readonly Guid ScriptId = Guid.NewGuid();
        private static readonly Guid ObjectiveId = Guid.NewGuid();

        // Rows that belong to a character but are written the moment they change, not with the character.
        private static readonly Type[] StoredAsTheyChange =
        [
            typeof(Entities.BazaarItem), typeof(Entities.CharacterActPart),
            typeof(Entities.CharacterRelation),
            typeof(Entities.FamilyCharacter), typeof(Entities.FamilyWait), typeof(Entities.Mail), typeof(Entities.MallDelivery),
            typeof(Entities.TimeSpaceRecord), typeof(Entities.Warehouse),
        ];

        private readonly Dictionary<string, object?> _before = [];
        private readonly List<Func<DbContext, Task>> _tables = [];
        private PostgresDatabase _database;
        private TestWorld World;
        private ClientSession Session;
        private long CharacterId;
        private int _values;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            Session = await World.CreateSessionAsync();
            CharacterId = Session.Character.CharacterId;
            Session.ClearPlayerEntity();

            World.Inject(Dao<Entities.Title, TitleDto, Guid>());
            World.Inject(Dao<Entities.CharacterQuest, CharacterQuestDto, Guid>());
            World.Inject(Dao<Entities.CharacterQuestObjective, CharacterQuestObjectiveDto, Guid>());
            World.Inject(Dao<Entities.Respawn, RespawnDto, long>());
            World.Inject(Dao<Entities.StaticBuff, StaticBuffDto, long>());
            World.Inject(Dao<Entities.Script, ScriptDto, Guid>());
            World.Inject<ICardCatalog>(new CardCatalog([new CardDto { CardId = CardId }], [], []));
            World.Inject<INpcMonsterCatalog>(new NpcMonsterCatalog([new NpcMonsterDto { NpcMonsterVNum = PetVNum, MaxHp = 1000, MaxMp = 1000 }]));
            World.Inject<IQuestCatalog>(new QuestCatalog([new QuestDto { QuestId = QuestId }],
                [new QuestObjectiveDto { QuestObjectiveId = ObjectiveId, QuestId = QuestId }], new NpcTalkButtonCatalog([])));
            World.Inject<IBuffService>(World.Create<BuffService>());
            World.Inject<IStaticBuffService>(World.Create<StaticBuffService>());
            // A training course, which every class keeps.
            var skills = new List<SkillDto> { new() { SkillVNum = SkillVNum } };
            World.Inject(skills);
            World.Inject<ISkillCatalog>(new SkillCatalog(skills));
            World.Inject<IFishingCatalog>(new FishingCatalog([new FishDto { ItemVNum = FishVNum }], [], [], []));
            World.Inject<ISkillService>(World.Create<SkillService>());
            World.UseReal<IMateStatsService, MateStatsService>();
            World.Inject<IMateService>(World.Create<MateService>());
            World.Inject<IMinilandRegistry>(new MinilandRegistry());
            World.Inject<IMinilandService>(World.Create<MinilandService>());
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task EverythingStoredOfACharacterSurvivesALoadAndASave()
        {
            await new Spec("Every column stored for a character is loaded into the game and written back unchanged, but for when they were last online")
                .GivenAsync(ACharacterWithEveryColumnFilled)
                .AndAsync(TheCharacterIsLoaded)
                .AndAsync(WhatWasStoredIsWiped)
                .WhenAsync(SavingTheCharacter)
                .ThenAsync(TheSameValuesAreStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public void EveryTableOfACharacterIsRoundTrippedOrKnownToBeStoredElsewhere()
        {
            using var context = _database.CreateContext();
            var character = context.Model.FindEntityType(typeof(Entities.Character)).NotNull();
            var owned = character.GetReferencingForeignKeys()
                .Select(k => k.DeclaringEntityType.GetRootType().ClrType)
                .Where(t => t != typeof(Entities.ItemInstance))
                .Distinct();
            var saved = new[]
            {
                typeof(Entities.InventoryItemInstance), typeof(Entities.CharacterQuest), typeof(Entities.QuicklistEntry),
                typeof(Entities.StaticBonus), typeof(Entities.StaticBuff), typeof(Entities.Title), typeof(Entities.Respawn),
                typeof(Entities.Mate), typeof(Entities.Miniland), typeof(Entities.CharacterSkill), typeof(Entities.CompletedTimeSpace),
                typeof(Entities.CharacterFish), typeof(Entities.RaidHelp), typeof(Entities.RaidWin),
            };

            Assert.AreEqual(string.Join(", ", saved.Concat(StoredAsTheyChange).Select(t => t.Name).Order()), string.Join(", ", owned.Select(t => t.Name).Order()),
                "A new table of a character is either saved with it, and then filled in this test, or added to the ones stored as they change.");
        }

        private async Task ACharacterWithEveryColumnFilled()
        {
            await using var context = _database.CreateContext();
            context.Add(new Entities.Card { CardId = CardId, Name = "card" });
            context.Add(new Entities.Skill { SkillVNum = SkillVNum, Name = "skill" });
            context.Add(new Entities.Quest { QuestId = QuestId, Title = "title", Desc = "desc" });
            context.Add(new Entities.QuestObjective { QuestObjectiveId = ObjectiveId, QuestId = QuestId });
            context.Add(new Entities.Fish { ItemVNum = FishVNum });
            context.Add(new Entities.Script { Id = ScriptId, StepType = "step" });
            context.Add(new Entities.RespawnMapType { RespawnMapTypeId = RespawnType.DefaultAct1, MapId = TestWorld.ShopMapId, Name = "respawn" });
            context.Add(new Entities.Portal
            {
                Type = PortalType.Miniland, SourceMapId = TestWorld.ShopMapId, DestinationMapId = TestWorld.MinilandMapId
            });
            await context.SaveChangesAsync();

            var account = await context.Set<Entities.Account>().SingleAsync(a => a.AccountId == Session.Account.AccountId);
            Fill(context.Entry(account));
            var character = await context.Set<Entities.Character>().SingleAsync(c => c.CharacterId == CharacterId);
            Fill(context.Entry(character));
            character.Hp = 5;
            character.Mp = 4;

            Entities.ItemInstance[] items =
            [
                new Entities.ItemInstance(), new Entities.UsableInstance(), new Entities.WearableInstance(),
                new Entities.SpecialistInstance(), new Entities.BoxInstance(),
            ];
            foreach (var item in items)
            {
                Add(context, item).ItemVNum = 1012;
                Add(context, new Entities.InventoryItemInstance()).ItemInstanceId = item.Id;
            }

            var furniture = context.ChangeTracker.Entries<Entities.InventoryItemInstance>().First().Entity;
            furniture.Type = NoscorePocketType.Miniland;
            Add(context, new Entities.MinilandObject()).InventoryItemInstanceId = furniture.Id;
            Add(context, new Entities.Miniland());
            Add(context, new Entities.Mate());
            Add(context, new Entities.CharacterSkill());
            Add(context, new Entities.CompletedTimeSpace());
            Add(context, new Entities.CharacterFish());
            Add(context, new Entities.RaidHelp());
            Add(context, new Entities.RaidWin());
            Add(context, new Entities.QuicklistEntry());
            Add(context, new Entities.StaticBonus());
            Add(context, new Entities.StaticBuff());
            Add(context, new Entities.Title());
            Add(context, new Entities.Respawn());
            var quest = Add(context, new Entities.CharacterQuest());
            // The counts of a finished quest are never loaded: QuestSaveTests covers those.
            quest.CompletedOn = null;
            Add(context, new Entities.CharacterQuestObjective()).CharacterQuestId = quest.Id;
            await context.SaveChangesAsync();

            await ReadAsync(_before);
        }

        private T Add<T>(DbContext context, T row) where T : class
        {
            var entry = context.Entry(row);
            Fill(entry);
            context.Add(row);
            _tables.Add(c => c.Set<T>().LoadAsync());
            return row;
        }

        private void Fill(EntityEntry entry)
        {
            if (entry.Entity is Entities.Base.SynchronizableBaseEntity { Id: var id } row && id == Guid.Empty)
            {
                row.Id = Guid.NewGuid();
            }

            foreach (var property in entry.Properties.Where(p => !p.Metadata.IsPrimaryKey() && !p.Metadata.IsShadowProperty()))
            {
                var principal = property.Metadata.GetContainingForeignKeys().FirstOrDefault()?.PrincipalEntityType.ClrType;
                property.CurrentValue = principal == null ? NextValue(property.Metadata) : ReferenceTo(principal, property.CurrentValue);
            }
        }

        private object? ReferenceTo(Type principal, object? current) => principal.Name switch
        {
            nameof(Entities.Character) => CharacterId,
            nameof(Entities.Map) => TestWorld.ShopMapId,
            nameof(Entities.Script) => ScriptId,
            nameof(Entities.Card) => CardId,
            nameof(Entities.Quest) => QuestId,
            nameof(Entities.QuestObjective) => ObjectiveId,
            nameof(Entities.NpcMonster) => PetVNum,
            nameof(Entities.Skill) => SkillVNum,
            nameof(Entities.Fish) => FishVNum,
            nameof(Entities.RespawnMapType) => RespawnType.DefaultAct1,
            _ => current
        };

        // Small, never a default, and different from one column to the next, so a dropped or swapped column shows.
        private object NextValue(IProperty property)
        {
            var number = _values++ % 90 + 2;
            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            return type switch
            {
                _ when type.IsEnum => Enum.GetValues(type).Cast<object>().First(v => Convert.ToInt64(v) > 0),
                _ when type == typeof(bool) => true,
                _ when type == typeof(string) => $"{property.Name}{number}"[..Math.Min(property.GetMaxLength() ?? 20, $"{property.Name}{number}".Length)],
                _ when type == typeof(Instant) => World.Clock.GetCurrentInstant() + Duration.FromHours(number),
                _ when type == typeof(Guid) => Guid.NewGuid(),
                _ when type == typeof(List<CarvedRune>) => new List<CarvedRune> { new(RuneType.WeaponWolfPower, (byte)(number % 6 + 1), true) },
                _ when type == typeof(List<short>) => new List<short> { (short)number, 1 },
                _ => Convert.ChangeType(number, type)
            };
        }

        private async Task TheCharacterIsLoaded()
        {
            Session.InitializeAccount((await World.AccountDao.FirstOrDefaultAsync(a => a.AccountId == Session.Account.AccountId)).NotNull());
            var row = (await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == CharacterId)).NotNull();
            var player = await World.Create<CharacterLoadService>().LoadAsync(Session, row);
            await World.Create<IMinilandService>().InitializeAsync(player, World.MapInstanceGeneratorService);
        }

        private async Task WhatWasStoredIsWiped()
        {
            await using var context = _database.CreateContext();
            foreach (var row in (await RowsAsync(context)).AsEnumerable().Reverse())
            {
                if (row.Entity is not (Entities.Account or Entities.Character))
                {
                    row.State = EntityState.Deleted;
                    continue;
                }

                foreach (var property in row.Properties.Where(p => !p.Metadata.IsPrimaryKey() && !p.Metadata.IsConcurrencyToken && !p.Metadata.IsForeignKey()))
                {
                    property.CurrentValue = property.Metadata.IsNullable ? null
                        : property.Metadata.ClrType == typeof(string) ? string.Empty
                        : Activator.CreateInstance(property.Metadata.ClrType);
                }
            }

            await context.SaveChangesAsync();
        }

        private async Task SavingTheCharacter() => Assert.IsTrue(await World.Create<SaveService>().SaveAsync(Session));

        private async Task TheSameValuesAreStored()
        {
            var after = new Dictionary<string, object?>();
            await ReadAsync(after);
            var lost = _before.Where(b => b.Key != $"{nameof(Entities.Character)}.{nameof(Entities.Character.LastOnlineAt)}")
                .Where(b => !after.TryGetValue(b.Key, out var value) || !Equals(b.Value, value))
                .Select(b => $"{b.Key}: stored {b.Value}, came back as {(after.TryGetValue(b.Key, out var value) ? value ?? "null" : "no row")}");
            Assert.AreEqual(string.Empty, string.Join(Environment.NewLine, lost));
        }

        private async Task ReadAsync(Dictionary<string, object?> values)
        {
            await using var context = _database.CreateContext();
            foreach (var row in await RowsAsync(context))
            {
                // A pocket place is found again by its id; the other rows are alone in their table, and may be given a new one.
                var id = row.Entity is Entities.InventoryItemInstance place ? place.Id.ToString() : string.Empty;
                foreach (var property in row.Properties.Where(p => !p.Metadata.IsPrimaryKey() && !p.Metadata.IsConcurrencyToken))
                {
                    values[$"{row.Metadata.ClrType.Name}{id}.{property.Metadata.Name}"] =
                        property.CurrentValue switch
                        {
                            List<CarvedRune> runes => string.Join(", ", runes),
                            List<short> types => string.Join(", ", types),
                            var value => value,
                        };
                }
            }
        }

        private async Task<List<EntityEntry>> RowsAsync(DbContext context)
        {
            await context.Set<Entities.Account>().Where(a => a.AccountId == Session.Account.AccountId).LoadAsync();
            await context.Set<Entities.Character>().LoadAsync();
            foreach (var load in _tables)
            {
                await load(context);
            }

            return context.ChangeTracker.Entries().ToList();
        }

        private IDao<TDto, TPk> Dao<TEntity, TDto, TPk>() where TEntity : class where TPk : struct =>
            new Dao<TEntity, TDto, TPk>(NullLogger<Dao<TEntity, TDto, TPk>>.Instance, TestLocalizers.DaoLog, World.DbContextBuilder,
                (IDaoMapper<TEntity, TDto>)(object)EntityMapper.Instance);
    }
}
