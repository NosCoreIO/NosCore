//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using VerifyMSTest;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Puts one line of each card effect on a player, a partner, a pet and a monster, measures what it changes, and
    // writes who it works on into the documentation. One that leaves somebody out needs its reason here.
    [TestClass]
    public class CardEffectBearerTests : VerifyBase
    {
        private const short SkillVNum = 900;
        private const short MonsterVNum = 40;
        private const byte SkillRange = 5;
        private const int Mana = 1000;

        private const string Introduction = """
            # Who a card effect works on

            Generated from the code by `CardEffectBearerTests`, which puts each effect on a player, a partner, a pet and a
            monster and measures the hits they deal and take, their maximum HP and MP, their speed and the terms of a
            skill they cast. An effect that changes none of these is not listed.


            """;

        private static readonly Dictionary<BCardEffect, string> Reasons = new (string Why, BCardEffect[] Effects)[]
        {
            ("No card a monster can get changes its maximum.",
            [
                BCardEffect.RecoveryMaxHpIncreased, BCardEffect.RecoveryMaxHpDecreased, BCardEffect.RecoveryMaxMpIncreased,
                BCardEffect.RecoveryMaxMpDecreased, BCardEffect.MaxHpmpMaximumHpIncreased, BCardEffect.MaxHpmpMaximumHpDecreased,
                BCardEffect.MaxHpmpMaximumMpIncreased, BCardEffect.MaxHpmpMaximumMpDecreased, BCardEffect.MaxHpmpIncreasesMaximumHp,
                BCardEffect.MaxHpmpDecreasesMaximumHp, BCardEffect.MaxHpmpIncreasesMaximumMp, BCardEffect.MaxHpmpDecreasesMaximumMp,
                BCardEffect.MaxHpmpMaximumHpmpIncreased, BCardEffect.MaxHpmpMaximumHpmpDecreased, BCardEffect.NoDefeatAndNoDamageMaxHpIncreased,
                BCardEffect.NoDefeatAndNoDamageMaxHpDecreased, BCardEffect.MaxHpIncreased, BCardEffect.MaxHpDecreased, BCardEffect.MaxMpIncreased,
                BCardEffect.MaxMpDecreased
            ]),
            ("Only a player has heat points.",
            [
                BCardEffect.FrozenDebuffCriticalChanceByHeatPoints, BCardEffect.HeatPointsAttackByHeatPoints, BCardEffect.HeatPointsAttackRangeByHeatPoints
            ]),
            ("Its sentence is about monsters.", [BCardEffect.BearSpiritDamageAgainstMonsters]),
            ("No recording shows a NosMate's or a monster's cooldown reset by a card.", [BCardEffect.AttackSkillCooldownResetChance, BCardEffect.UsesWithoutCooldown]),
        }.SelectMany(group => group.Effects.Select(effect => (Effect: effect, group.Why))).ToDictionary(entry => entry.Effect, entry => entry.Why);

        private static readonly string[] Names = ["Player", "Partner", "Pet", "Monster"];

        private static readonly EquipmentStats Gear = new()
        {
            Element = ElementType.Fire, FairyWorn = true, ElementRate = 50, CriticalChance = 15, DistanceCriticalChance = 15,
            MinHit = 1000, MaxHit = 1000, MinDistance = 1000, MaxDistance = 1000, HitRate = 5000, DistanceRate = 5000,
            DefenceDodge = 100, DistanceDefenceDodge = 100, CloseDefence = 100, DistanceDefence = 100, MagicDefence = 100,
            FireResistance = 10, WaterResistance = 10, LightResistance = 10, DarkResistance = 10
        };

        // The boosts of every element only reach a hit through its own element, whose stats are measured.
        private static readonly PropertyInfo[] Stats = typeof(CombatStats).GetProperties()
            .Where(stat => stat.Name is not (nameof(CombatStats.Buffs) or nameof(CombatStats.ElementBoosts))).ToArray();

        private TestWorld World;
        private ClientSession Session;
        private MapInstance Map;
        private Mate Partner;
        private Mate Pet;
        private MonsterComponentBundle Monster;
        private MonsterComponentBundle Target;
        private int Hits;
        private SkillDto Skill;
        private BattleStatsProvider Provider;
        private VitalityService Vitality;
        private MateVitalityService MateVitality;
        private CastTermsService Terms;
        private SkillUseService PlayerCasts;
        private MateSkillCastService MateCasts;
        private AttackBehaviour MonsterAttacks;
        private GameObject.Services.SpeedCalculationService.SpeedCalculationService Speeds;

        private IReadOnlyList<IAliveEntity> Bearers => [Session.Character, Partner.Entity.NotNull(), Pet.Entity.NotNull(), Monster];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Map = Session.Character.MapInstance;
            Map.Map = OpenMap();
            Skill = new SkillDto { SkillVNum = SkillVNum, CastId = 5, SkillType = 1, Range = SkillRange, TargetRange = 3, Cooldown = 100, MpCost = 50 };

            // The same gear for all four, so that a percentage has something to work on.
            World.Freeze<Mock<ILastingEffectService>>().Setup(l => l.Of(It.IsAny<IAliveEntity>())).Returns(new LastingEffects(Gear, []));
            World.Freeze<Mock<IBattleService>>().Setup(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .Callback(() => Hits++).ReturnsAsync(true);
            World.Inject(new List<SkillDto> { Skill });
            World.Inject(new List<NpcMonsterSkillDto> { new() { NpcMonsterSkillId = 1, NpcMonsterVNum = MonsterVNum, SkillVNum = SkillVNum, Rate = 100 } });
            World.UseReal<IBuffService, BuffService>().UseReal<INpcCombatCatalog, NpcCombatCatalog>()
                .UseReal<IMateVitalityService, MateVitalityService>().UseReal<IMateStrikeService, MateStrikeService>()
                .UseReal<ISkillCastService, SkillCastService>();

            Session.Character.Skills[SkillVNum] = new CharacterSkill { SkillVNum = SkillVNum, Skill = Skill };
            Partner = await OutAsync(TestMates.Partner(Session.Character.CharacterId, level: 50));
            Pet = await OutAsync(TestMates.Pet(Session.Character.CharacterId, level: 50));
            var kind = Fighter(MonsterVNum);
            Map.LoadMonsters([
                    new MapMonsterDto { MapMonsterId = 9100, MapX = 1, MapY = 1, VNum = MonsterVNum },
                    new MapMonsterDto { MapMonsterId = 9101, MapX = 1, MapY = 1, VNum = MonsterVNum }
                ], new NpcMonsterCatalog([kind]));
            Monster = Map.EnumerateMonsters().Single(m => m.VisualId == 9100);
            Target = Map.EnumerateMonsters().Single(m => m.VisualId == 9101);

            Provider = World.Create<BattleStatsProvider>();
            Vitality = World.Create<VitalityService>();
            MateVitality = World.Create<MateVitalityService>();
            Terms = World.Create<CastTermsService>();
            PlayerCasts = World.Create<SkillUseService>();
            MateCasts = World.Create<MateSkillCastService>();
            MonsterAttacks = World.Create<AttackBehaviour>();
            Speeds = World.Create<GameObject.Services.SpeedCalculationService.SpeedCalculationService>();
        }

        [TestMethod]
        public async Task TheDocumentationShowsWhoEachEffectWorksOn()
        {
            var bare = await Task.WhenAll(Bearers.Select(bearer => MeasureAsync(bearer, null)));
            var alike = new StringBuilder();
            var differing = new StringBuilder();
            var partial = new List<BCardEffect>();
            foreach (var effect in Enum.GetValues<BCardEffect>().Where(e => e != 0).Distinct())
            {
                var changes = new List<string>[Names.Length];
                for (var i = 0; i < Names.Length; i++)
                {
                    var held = await MeasureAsync(Bearers[i], effect);
                    changes[i] = held.Where(entry => entry.Value != bare[i][entry.Key]).Select(entry => entry.Key).ToList();
                }

                var all = changes.SelectMany(c => c).Distinct().ToList();
                if (all.Count == 0)
                {
                    continue;
                }

                if (changes.All(c => c.Count == all.Count))
                {
                    alike.Append($"| {effect} | {string.Join(", ", all)} |\n");
                    continue;
                }

                partial.Add(effect);
                var reason = Reasons.GetValueOrDefault(effect);

                differing.Append($"| {effect} | {string.Join(" | ", changes.Select(c => string.Join(", ", c)))} | {reason} |\n");
            }

            Assert.AreEqual("", string.Join(", ", Reasons.Keys.Except(partial)), "these work on all four now: take their reason out");
            Assert.AreEqual("", string.Join(", ", partial.Except(Reasons.Keys)), "these work on some bearers only: make them work on the others or say why not");
            await Verify($"""
                {Introduction}## On some of them only

                | Effect | {string.Join(" | ", Names)} | Why |
                |---|---|---|---|---|---|
                {differing}
                ## On all four

                | Effect | Changes |
                |---|---|
                {alike}
                """, "md").UseDirectory("../../../../documentation").UseFileName("card-effect-bearers");
        }

        private async Task<Dictionary<string, string>> MeasureAsync(IAliveEntity bearer, BCardEffect? effect)
        {
            var buffs = bearer.BuffState().NotNull();
            buffs.Clear();
            bearer.Hp = bearer.MaxHp;
            buffs[1] = new BuffInstance(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue, [effect is { } line
                ? new BCardDto { Type = line.Type(), SubType = line.SubType(), FirstData = 20, SecondData = 30 }
                : new BCardDto()]);

            var stats = Provider.GetStats(bearer);
            var measured = new Dictionary<string, string>
            {
                ["hits"] = string.Join(";", Stats.Select(stat => Text(stat.GetValue(stats)))),
                ["speed"] = $"{Speed(bearer)}",
                ["maximum"] = await MaximumAsync(bearer),
                ["cast time"] = string.Join(";", Enum.GetValues<AttackKind>().Select(kind => Terms.CastTimeMs(bearer, 11, kind))),
            };

            foreach (var type in new byte[] { 0, 1, 2 })
            {
                Skill.Type = type;
                Add("MP cost", $"{await MpSpentAsync(bearer)}");
                Add("cooldown", $"{await CooldownAsync(bearer)}");
            }

            measured["range"] = $"{await FarthestHitAsync(bearer)}";
            buffs.Clear();
            await MaximumAsync(bearer);
            return measured;

            void Add(string name, string value) => measured[name] = measured.GetValueOrDefault(name) + ";" + value;
        }

        // A player held in place is told so beside a speed that stays the same.
        private byte Speed(IAliveEntity bearer) => bearer is PlayerComponentBundle player
            ? player.GenerateCond().NoMove ? (byte)0 : Speeds.CalculateSpeed(player)
            : Speeds.CalculateSpeed((INonPlayableEntity)bearer);

        private async Task<string> MaximumAsync(IAliveEntity bearer)
        {
            switch (bearer)
            {
                case PlayerComponentBundle player: Vitality.Refresh(player); break;
                case MateComponentBundle mate: await MateVitality.RefreshAsync(mate); break;
            }

            return $"{bearer.MaxHp};{bearer.MaxMp}";
        }

        private async Task<int> MpSpentAsync(IAliveEntity bearer)
        {
            await CastAsync(bearer, 1);
            return Mana - bearer.Mp;
        }

        private async Task<int> CooldownAsync(IAliveEntity bearer)
        {
            var from = World.Clock.GetCurrentInstant();
            await CastAsync(bearer, 1);
            var readyAt = bearer switch
            {
                PlayerComponentBundle player => new() { [SkillVNum] = from + player.Skills[SkillVNum].CommittedCooldown.GetValueOrDefault() },
                MateComponentBundle mate => mate.NextUsableAt,
                _ => Monster.World.TryGetComponent<SkillCooldownComponent>(Monster.Entity).NotNull().NextUsableAt,
            };
            return readyAt.TryGetValue(SkillVNum, out var until) ? (int)(until - from).TotalMilliseconds : 0;
        }

        private async Task<int> FarthestHitAsync(IAliveEntity bearer)
        {
            var farthest = 0;
            for (var distance = SkillRange - 3; distance <= 2 * SkillRange; distance++)
            {
                Hits = 0;
                await CastAsync(bearer, distance);
                farthest = Hits > 0 ? distance : farthest;
            }

            return farthest;
        }

        private async Task CastAsync(IAliveEntity bearer, int distance)
        {
            bearer.Mp = Mana;
            bearer.PositionX = 1;
            bearer.PositionY = 1;
            Target.PositionX = (short)(1 + distance);
            Target.PositionY = 1;
            switch (bearer)
            {
                case PlayerComponentBundle player:
                    player.Skills[SkillVNum].LastUse = null;
                    await PlayerCasts.UseAsync(Session, new UseSkillPacket { CastId = Skill.CastId, TargetVisualType = VisualType.Monster, TargetId = Target.VisualId });
                    break;
                case MateComponentBundle { Mate: var mate } entity:
                    entity.NextUsableAt.Clear();
                    await MateCasts.CastAsync(Session.Character, mate, Skill, 0, Target);
                    break;
                default:
                    Monster.World.TryGetComponent<SkillCooldownComponent>(Monster.Entity)?.NextUsableAt.Clear();
                    await MonsterAttacks.RunAsync(Monster, Target);
                    break;
            }
        }

        private async Task<Mate> OutAsync(Mate mate)
        {
            mate.NpcMonster = Fighter(mate.VNum);
            mate.LevelMaxHp = mate.LevelMaxMp = 5000;
            Session.Character.Mates[mate.MateTransportId] = mate;
            await mate.SpawnAsync(Session.Character, Map, 1, 1, World.Create<PartnerSkillCatalog>());
            return mate;
        }

        private static NpcMonsterDto Fighter(short vnum) => new()
        {
            NpcMonsterVNum = vnum, Level = 50, MaxHp = 5000, MaxMp = 5000, Speed = 10, CanWalk = true, BasicRange = SkillRange, BasicCooldown = 10, BasicHitChance = 5,
            DamageMinimum = 500, DamageMaximum = 500, Concentrate = 100, CriticalChance = 10, CriticalRate = 50,
            CloseDefence = 100, DistanceDefence = 100, MagicDefence = 100, DefenceDodge = 100, DistanceDefenceDodge = 100,
            Element = (byte)ElementType.Fire, ElementRate = 50, FireResistance = 10, WaterResistance = 10, LightResistance = 10, DarkResistance = 10,
        };

        private static GameObject.Map.Map OpenMap() => new()
        {
            MapId = 0, NameI18NKey = "open", Data = [40, 0, 40, 0, .. new byte[1600]]
        };

        private static string Text(object? value) => value is IEnumerable list ? string.Join(",", list.Cast<object>()) : $"{value}";
    }
}
