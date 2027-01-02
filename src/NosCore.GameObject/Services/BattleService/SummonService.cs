//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Map;
using NosCore.GameObject.Services.SkillService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

public interface ISummonService
{
    // Spawns, within a few cells of the source, every monster its summon cards call for, on the source's side.
    Task SummonAsync(IAliveEntity source, IEnumerable<BCardDto> cards);

    // A monster with type 26 subtype 21 among its own cards calls these when it attacks and strikes nobody, as a
    // Wiggler does with its Small Wigglers. In a mode of direct damage it strikes like any other, and this returns false.
    Task<bool> SummonInsteadOfStrikingAsync(IAliveEntity attacker);

    // Type 38 subtypes 1 and 2 on a monster's own cards: its monsters come out on its cell once its MP runs out.
    Task SummonOutOfMpAsync(MonsterComponentBundle monster);

    /// <summary>Rolls the 104/31 and 104/32 cards of whoever was hit: one or two monsters of their second value appear on its side.</summary>
    Task SummonOnDefenceAsync(IAliveEntity target, IEnumerable<BCardDto> cards);

    // Type 77 subtype 1 on an attacker's own cards: on a lucky attack it calls monsters that fight on its side.
    Task SummonAlliesAsync(IAliveEntity attacker);

    // Type 69 subtype 1 on a skill: on a lucky cast it drops a monster on the given cell that fights on the caster's side.
    Task SetTrapsAsync(IAliveEntity caster, IEnumerable<BCardDto> cards, short x, short y);

    // The hero a synchronisation card calls up beside its bearer: it only strikes when told to, and its HP run out in seconds.
    Task<MonsterComponentBundle?> CallHeroAsync(IAliveEntity caster, short npcMonsterVNum);

    // Type 48 subtype 2 on a skill: plants that many mines next to the caster, fighting on its side.
    Task PlantMinesAsync(IAliveEntity caster, IEnumerable<BCardDto> cards);

    // Type 48 subtype 1 on a skill: plants a bomb next to the caster, which waits to be set off.
    Task PlantBombAsync(IAliveEntity caster, IEnumerable<BCardDto> cards);

    // The same skill cast again: the caster's bomb lights up. Returns the blow it is about to deal, or null without a bomb.
    Task<BombBlast?> LightBombAsync(IAliveEntity caster, SkillInfo skill);

    // Type 83 subtype 4 on a skill: meteorites land around the cell the skill was aimed at, on the caster's side.
    Task DropMeteoritesAsync(IAliveEntity caster, short skillVNum, IEnumerable<BCardDto> cards, short x, short y);

    // Type 80 subtype 1 on a skill: the caster's dark clones appear around it, each after the skill's target.
    Task SummonClonesAsync(IAliveEntity caster, IAliveEntity target, short skillVNum, IEnumerable<BCardDto> cards);

    // Type 46 subtype 4 on a skill, "Transforms %s into %s": every monster of the first kind on the map becomes one of the second.
    Task TransformMonstersAsync(IAliveEntity caster, SkillInfo skill);

    // Type 77 subtype 2 on a summon's death cards: its summoner gets that share of its maximum HP back.
    Task ReturnHpToSummonerAsync(MonsterComponentBundle summon);

    // Takes the dead summons off the map and makes those whose time is up disappear.
    Task TickAsync(MapInstance map);
}

public sealed record BombBlast(MonsterComponentBundle Bomb, SkillDto Strike);

public sealed class SummonService(INpcMonsterCatalog npcMonsters, IRandomProvider random, INpcCombatCatalog combatCatalog,
    IClock clock, IBuffService buffService, IGameEventDispatcher gameEvents, ISessionRegistry sessionRegistry,
    List<SkillSummonDto> skillSummons, ISkillCatalog skills, IAggroService aggroService)
    : ISummonService, ISingletonService
{
    // A packet trace of 56 such attacks shows one, two or three allies about as often each.
    private const int MostAlliesPerAttack = 3;

    // How long the traces show a summon staying that lives by neither its HP nor its first blow, such as a Smog Cloud.
    private static readonly Duration AllyLifetime = Duration.FromSeconds(5);

    private static readonly Duration HolyTotemLifetime = Duration.FromMilliseconds(12500);

    // A Soul Spider's 20,210 HP would keep it for over an hour, and the traces show none beyond seven seconds.
    private const int MostHpToWearAway = 1000;

    // In the traces the monster a worn armour calls leaves 19 to 20 seconds after it appears.
    private static readonly Duration DefenderLifetime = Duration.FromSeconds(20);

    // Drawn twice from the summon to its summoner as the HP flows back.
    private const int ReturnHpEffect = 4328;

    public Task SummonAsync(IAliveEntity source, IEnumerable<BCardDto> cards) => SpawnAsync(source, cards, card => card.Effect() switch
    {
        BCardEffect.SummonsSummonUponDeath or BCardEffect.SummonsSummons => card.FirstData,
        BCardEffect.SummonsSummonUponDeathChance or BCardEffect.SummonsSummonningChance
            or BCardEffect.SummonSkillCallAdd or BCardEffect.SummonSkillCallSecondAdd
            => random.RollsPercent(card.FirstData) ? 1 : 0,
        _ => 0,
    }, source is MonsterComponentBundle { SummonSpread: { } scripted } ? scripted : source.FightsForPlayers() ? AllySpread : Spread);

    public async Task<bool> SummonInsteadOfStrikingAsync(IAliveEntity attacker)
    {
        var called = combatCatalog.SummonsInPlaceOfABlow(attacker).ToArray();
        if (called.Length == 0)
        {
            return false;
        }

        await SpawnAsync(attacker, called, card => card.FirstData, startsFighting: true);
        return true;
    }

    public Task SummonOutOfMpAsync(MonsterComponentBundle monster) => monster.NpcMonster is not { } kind
        ? Task.CompletedTask
        : SpawnAsync(monster, combatCatalog.GetNpcBCards(kind.NpcMonsterVNum), card => card.Effect() switch
        {
            BCardEffect.CountSummon => card.FirstData,
            BCardEffect.CountSummonChance => random.RollsPercent(card.FirstData) ? 1 : 0,
            _ => 0,
        }, spread: 0);

    public Task SummonOnDefenceAsync(IAliveEntity target, IEnumerable<BCardDto> cards) => SpawnAsync(target, cards, card => card.Effect() switch
    {
        BCardEffect.SummonMonsterOnDefence => random.RollsPercent(card.FirstData) ? 1 : 0,
        BCardEffect.SummonTwoMonstersOnDefence => random.RollsPercent(card.FirstData) ? 2 : 0,
        BCardEffect.SummonsSummonningChance when card.NpcMonsterVNum != null => random.RollsPercent(card.FirstData) ? 1 : 0,
        _ => 0,
    }, target.FightsForPlayers() ? AllySpread : Spread, DefenderLifetime);

    private Task SpawnAsync(IAliveEntity source, IEnumerable<BCardDto> cards, Func<BCardDto, int> countOf, int spread = Spread,
        Duration? allyLifetime = null, bool startsFighting = false)
    {
        var summons = new List<NpcMonsterDto>();
        foreach (var card in cards)
        {
            var count = countOf(card);
            if (count <= 0 || npcMonsters.GetNpcMonster(card.SecondData) is not { } summoned)
            {
                continue;
            }

            summons.AddRange(Enumerable.Repeat(summoned, count));
        }

        if (summons.Count == 0 || source.MapInstance == null)
        {
            return Task.CompletedTask;
        }

        return source.OnMapAsync(async () =>
        {
            var map = source.MapInstance;
            foreach (var npcMonster in summons)
            {
                var (x, y) = CellNear(map.Map, source.PositionX, source.PositionY, spread);
                if (source.FightsForPlayers())
                {
                    await SpawnAllyAsync(map, source, npcMonster, x, y, lifetime: allyLifetime);
                    continue;
                }

                var monster = map.SpawnMonster(npcMonster, x, y, true, startsFighting ? true : null);
                await map.SendPacketAsync(monster.GenerateIn());
            }

            if (!source.FightsForPlayers())
            {
                await gameEvents.RaiseAsync(new MonstersCalledEvent(source, summons.Count));
            }
        });
    }

    // An ally appears next to its summoner.
    public Task SummonAlliesAsync(IAliveEntity attacker)
    {
        if (attacker is not INonPlayableEntity { NpcMonster: { } kind } || attacker.MapInstance == null)
        {
            return Task.CompletedTask;
        }

        var allies = new List<NpcMonsterDto>();
        foreach (var card in combatCatalog.GetNpcBCards(kind.NpcMonsterVNum))
        {
            if (card.Slot != 0 || card.Effect() != BCardEffect.SummonAndRecoverHpChanceSummon
                || random.Next(0, 100) >= card.FirstData || npcMonsters.GetNpcMonster(card.SecondData) is not { } ally)
            {
                continue;
            }

            allies.AddRange(Enumerable.Repeat(ally, random.Next(1, MostAlliesPerAttack + 1)));
        }

        if (allies.Count == 0)
        {
            return Task.CompletedTask;
        }

        return attacker.OnMapAsync(async () =>
        {
            if (attacker.MapInstance is not { } map)
            {
                return;
            }

            foreach (var npcMonster in allies)
            {
                var (x, y) = CellNear(map.Map, attacker.PositionX, attacker.PositionY, AllySpread);
                await SpawnAllyAsync(map, attacker, npcMonster, x, y);
            }
        });
    }

    public Task SetTrapsAsync(IAliveEntity caster, IEnumerable<BCardDto> cards, short x, short y)
    {
        var traps = cards
            .Where(card => card.Effect() == BCardEffect.FalconSkillCausingChanceLocation
                && random.RollsPercent(card.FirstData))
            .Select(card => npcMonsters.GetNpcMonster(card.SecondData))
            .OfType<NpcMonsterDto>()
            .ToList();
        if (traps.Count == 0 || caster.MapInstance == null)
        {
            return Task.CompletedTask;
        }

        return caster.OnMapAsync(async () =>
        {
            if (caster.MapInstance is not { } map)
            {
                return;
            }

            foreach (var npcMonster in traps)
            {
                await SpawnAllyAsync(map, caster, npcMonster, x, y);
            }
        });
    }

    private const int HeroNearest = 2;
    private const int HeroFarthest = 4;
    private const byte HeroDirection = 2;

    public Task<MonsterComponentBundle?> CallHeroAsync(IAliveEntity caster, short npcMonsterVNum) =>
        caster.OnMapAsync<MonsterComponentBundle?>(async () =>
        {
            if (caster.MapInstance is not { } map || npcMonsters.GetNpcMonster(npcMonsterVNum) is not { } hero)
            {
                return null;
            }

            var (x, y) = (caster.PositionX, caster.PositionY);
            for (var attempt = 0; attempt < CellAttempts; attempt++)
            {
                var cell = ((short)(caster.PositionX + Offset(HeroNearest, HeroFarthest)), (short)(caster.PositionY + Offset(HeroNearest, HeroFarthest)));
                if (map.Map.IsWalkable(cell.Item1, cell.Item2))
                {
                    (x, y) = cell;
                    break;
                }
            }

            return await SpawnAllyAsync(map, caster, hero, x, y, fights: false, HeroDirection);
        });

    public Task PlantMinesAsync(IAliveEntity caster, IEnumerable<BCardDto> cards)
    {
        var mines = new List<NpcMonsterDto>();
        foreach (var card in cards)
        {
            if (card.Effect() == BCardEffect.SecondSpCardPlantSelfDestructionBomb && card.FirstData > 0
                && npcMonsters.GetNpcMonster(card.SecondData) is { } mine)
            {
                mines.AddRange(Enumerable.Repeat(mine, card.FirstData));
            }
        }

        if (mines.Count == 0 || caster.MapInstance == null)
        {
            return Task.CompletedTask;
        }

        return caster.OnMapAsync(async () =>
        {
            if (caster.MapInstance is not { } map)
            {
                return;
            }

            foreach (var npcMonster in mines)
            {
                var (x, y) = CellNear(map.Map, caster.PositionX, caster.PositionY, AllySpread);
                await SpawnAllyAsync(map, caster, npcMonster, x, y);
            }
        });
    }

    // The fuse drawn on a bomb as it is set off.
    private const int BombFuseEffect = 4628;

    public Task PlantBombAsync(IAliveEntity caster, IEnumerable<BCardDto> cards)
    {
        if (cards.FirstOrDefault(card => card.Effect() == BCardEffect.SecondSpCardPlantBomb) is not { } card
            || npcMonsters.GetNpcMonster(card.SecondData) is not { } bomb || StrikeOf(bomb) is not { } strike)
        {
            return Task.CompletedTask;
        }

        return caster.OnMapAsync(async () =>
        {
            if (caster.MapInstance is not { } map)
            {
                return;
            }

            var (x, y) = CellNear(map.Map, caster.PositionX, caster.PositionY, AllySpread);
            var monster = await SpawnAllyAsync(map, caster, bomb, x, y);
            monster.World.AddComponent(monster.Entity, new ExplosiveComponent(null, strike.SkillVNum));
        });
    }

    public Task<BombBlast?> LightBombAsync(IAliveEntity caster, SkillInfo skill)
    {
        if (skill.BCards.FirstOrDefault(card => card.Effect() == BCardEffect.SecondSpCardPlantBomb) is not { } card)
        {
            return Task.FromResult<BombBlast?>(null);
        }

        return caster.OnMapAsync(async () =>
        {
            if (caster.MapInstance is not { } map || StandingBomb(map, caster, card.SecondData) is not { } bomb
                || StrikeOf(bomb.NpcMonster) is not { } strike)
            {
                return null;
            }

            await map.SendPacketAsync(caster.GenerateEff(skill.CastEffect));
            await map.SendPacketAsync(bomb.GenerateEff(BombFuseEffect));
            await ShowStrikeAsync(map, bomb, strike);
            return new BombBlast(bomb, strike);
        });
    }

    private static MonsterComponentBundle? StandingBomb(MapInstance map, IAliveEntity caster, int bombVNum)
    {
        foreach (var monster in map.EnumerateMonsters())
        {
            if (monster.IsAlive && monster.VNum == bombVNum && monster.Summoner()?.Entity == caster.Entity)
            {
                return monster;
            }
        }

        return null;
    }

    private SkillDto? StrikeOf(NpcMonsterDto npcMonster) =>
        combatCatalog.GetSkills(npcMonster.NpcMonsterVNum).FirstOrDefault() is { } own ? skills.GetSkill(own.SkillVNum) : null;

    private static Task ShowStrikeAsync(MapInstance map, MonsterComponentBundle monster, SkillDto strike) =>
        map.SendPacketAsync(new CtPacket
        {
            VisualType = monster.VisualType,
            VisualId = monster.VisualId,
            TargetVisualType = VisualType.Map,
            TargetId = -1,
            CastAnimationId = strike.CastAnimation,
            CastEffect = strike.CastEffect,
            SkillId = strike.SkillVNum,
        });

    public Task TransformMonstersAsync(IAliveEntity caster, SkillInfo skill)
    {
        var changes = skill.BCards.Where(card => card.Effect() == BCardEffect.SpecialBehaviourTransformInto).ToList();
        if (changes.Count == 0)
        {
            return Task.CompletedTask;
        }

        return caster.OnMapAsync(async () =>
        {
            if (caster.MapInstance is not { } map)
            {
                return;
            }

            foreach (var change in changes)
            {
                if (npcMonsters.GetNpcMonster(change.SecondData) is not { } into)
                {
                    continue;
                }

                // Traces show some changing beyond the skill's range, and none left behind.
                var changing = map.EnumerateMonsters()
                    .Where(monster => monster.IsAlive && monster.VNum == change.FirstData)
                    .ToList();
                foreach (var monster in changing)
                {
                    aggroService.Clear(monster);
                    await monster.TransformAsync(map, into);
                }
            }
        });
    }

    // The traces show 25 meteorites at level 76 and 29 at level 95: ten plus the card's level share.
    private const int BaseMeteorites = 10;

    // They land on random cells up to five cells from the aimed cell, never in its row or column.
    private const int MeteoriteSpread = 5;

    // Each one falls on its own between about one and eight seconds after it lands.
    private const int EarliestFallMs = 1150;
    private const int LatestFallMs = 8100;

    private const int MeteoriteCellAttempts = 10;

    public Task DropMeteoritesAsync(IAliveEntity caster, short skillVNum, IEnumerable<BCardDto> cards, short x, short y)
    {
        var count = cards
            .Where(card => card.Effect() == BCardEffect.MeteoriteTeleportCauseMeteoriteFall)
            .Sum(card => BaseMeteorites + BattleStatsProvider.ScaleByLevel(card, caster.Level));
        var kinds = skillSummons.Where(s => s.SkillVNum == skillVNum && s.Weight > 0).ToList();
        if (count <= 0 || kinds.Count == 0 || caster.MapInstance == null)
        {
            return Task.CompletedTask;
        }

        return caster.OnMapAsync(async () =>
        {
            if (caster.MapInstance is not { } map)
            {
                return;
            }

            var now = clock.GetCurrentInstant();
            for (var i = 0; i < count; i++)
            {
                if (npcMonsters.GetNpcMonster(DrawByWeight(kinds)) is not { } meteorite
                    || StrikeOf(meteorite) is not { } strike
                    || MeteoriteCell(map.Map, x, y) is not { } cell)
                {
                    continue;
                }

                var monster = await SpawnAllyAsync(map, caster, meteorite, cell.X, cell.Y);
                monster.World.AddComponent(monster.Entity, new ExplosiveComponent(
                    now.Plus(Duration.FromMilliseconds(random.Next(EarliestFallMs, LatestFallMs + 1))), strike.SkillVNum));
                await ShowStrikeAsync(map, monster, strike);
            }
        });
    }

    // The traces show all of the card's clones or one fewer about as often, never two of the same kind.
    private const int MissingClones = 1;

    // They stand up to two cells from the caster, never in its row or column.
    private const int CloneSpread = 2;

    public Task SummonClonesAsync(IAliveEntity caster, IAliveEntity target, short skillVNum, IEnumerable<BCardDto> cards)
    {
        var most = cards
            .Where(card => card.Effect() == BCardEffect.DarkCloneSummonSummonDarkCloneChance && random.RollsPercent(card.FirstData))
            .Sum(card => card.SecondData);
        var kinds = skillSummons.Where(s => s.SkillVNum == skillVNum)
            .Select(s => npcMonsters.GetNpcMonster(s.NpcMonsterVNum))
            .OfType<NpcMonsterDto>()
            .ToList();
        if (most <= 0 || kinds.Count == 0 || caster.MapInstance == null)
        {
            return Task.CompletedTask;
        }

        return caster.OnMapAsync(async () =>
        {
            if (caster.MapInstance is not { } map)
            {
                return;
            }

            for (var count = random.Next(most - MissingClones, most + 1); count > 0 && kinds.Count > 0; count--)
            {
                var kind = kinds[random.Next(0, kinds.Count)];
                kinds.Remove(kind);
                var cell = ((short)(caster.PositionX + Offset(CloneSpread)), (short)(caster.PositionY + Offset(CloneSpread)));
                var (x, y) = map.Map.IsWalkable(cell.Item1, cell.Item2) ? cell : (caster.PositionX, caster.PositionY);
                aggroService.Engage(await SpawnAllyAsync(map, caster, kind, x, y), target);
            }
        });
    }

    private short DrawByWeight(IReadOnlyList<SkillSummonDto> kinds)
    {
        var roll = random.Next(0, kinds.Sum(k => k.Weight));
        foreach (var kind in kinds)
        {
            roll -= kind.Weight;
            if (roll < 0)
            {
                return kind.NpcMonsterVNum;
            }
        }

        return kinds[^1].NpcMonsterVNum;
    }

    private (short X, short Y)? MeteoriteCell(Map.Map map, short x, short y)
    {
        for (var attempt = 0; attempt < MeteoriteCellAttempts; attempt++)
        {
            var cellX = (short)(x + Offset(MeteoriteSpread));
            var cellY = (short)(y + Offset(MeteoriteSpread));
            if (map.IsWalkable(cellX, cellY))
            {
                return (cellX, cellY);
            }
        }

        return null;
    }

    private int Offset(int spread) => Offset(1, spread);

    private int Offset(int nearest, int farthest) => random.Next(nearest, farthest + 1) * (random.Next(0, 2) == 0 ? -1 : 1);

    private async Task<MonsterComponentBundle> SpawnAllyAsync(MapInstance map, IAliveEntity summoner, NpcMonsterDto npcMonster, short x, short y,
        bool fights = true, byte direction = 0, Duration? lifetime = null)
    {
        var monster = map.SpawnMonster(npcMonster, x, y, false);
        // The miniatures of Creation walk and fight until they wear away. The traces show them at their own level 40, hitting
        // as hard for a level 85 caster as for a level 91 one; partners' allies and dark clones show a level near their summoner's.
        var isMiniature = npcMonster is { LosesHpOverTime: true, CanWalk: true };
        if (!isMiniature)
        {
            monster.Level = summoner.Level;
        }

        // Some of those that explode on an enemy and the miniatures are peaceful in their own data, and would never look for one.
        monster.IsHostile = fights && (monster.IsHostile || npcMonster.DisappearAfterHitting || isMiniature);
        monster.Direction = direction;
        monster.World.AddComponent(monster.Entity, new SummonerComponent(summoner.Entity, summoner.FightsForPlayers(),
            (lifetime ?? LifetimeOf(npcMonster)) is { } stays ? clock.GetCurrentInstant().Plus(stays) : null));
        await map.SendPacketAsync(monster.GenerateIn());
        return monster;
    }

    private static Duration? LifetimeOf(NpcMonsterDto npcMonster) => npcMonster switch
    {
        { NpcMonsterVNum: MonsterBundleExtensions.HolyTotem } => HolyTotemLifetime,
        { DisappearAfterSeconds: false } => null,
        { DisappearAfterHitting: true, MaxHp: <= MostHpToWearAway } => Duration.FromSeconds((double)npcMonster.MaxHp / WearAwayService.HpPerSecond),
        _ => AllyLifetime,
    };

    public async Task ReturnHpToSummonerAsync(MonsterComponentBundle summon)
    {
        var percent = combatCatalog.GetDeathBCards(summon.VNum)
            .Where(card => card.Effect() == BCardEffect.SummonAndRecoverHpRestoreHp)
            .Sum(card => card.FirstData);
        if (percent <= 0 || summon.Summoner() is not { IsAlive: true } summoner || summon.MapInstance is not { } map)
        {
            return;
        }

        var effect = new EffTPacket
        {
            VisualType = summon.VisualType,
            VisualId = summon.VisualId,
            TargetVisualType = summoner.VisualType,
            TargetVisualId = summoner.VisualId,
            EffectId = ReturnHpEffect,
        };
        await map.SendPacketsAsync(new[] { effect, effect });

        var healed = await summoner.OnMapAsync(() =>
        {
            var hp = Math.Min(summoner.MaxHp, summoner.Hp + summoner.MaxHp * percent / 100);
            var gained = hp - summoner.Hp;
            summoner.Hp = hp;
            return Task.FromResult(gained);
        });
        if (healed <= 0)
        {
            return;
        }

        await map.SendPacketAsync(summoner.GenerateRc(healed));
        await ShowHpAsync(summoner);
    }

    private Task ShowHpAsync(IAliveEntity entity) => entity switch
    {
        PlayerComponentBundle player => player.SendPacketAsync(player.GenerateStat()),
        MateComponentBundle mate when mate.Owner(sessionRegistry) is { } owner
            => owner.SendPacketAsync(mate.Mate.GeneratePst()),
        _ => Task.CompletedTask,
    };

    public async Task TickAsync(MapInstance map)
    {
        var now = clock.GetCurrentInstant();
        var (dead, leaving) = SummonSystem.TakeDue(map.EcsWorld, now);
        foreach (var entity in dead)
        {
            map.RemoveMonster(new MonsterComponentBundle(entity, map.EcsWorld));
        }

        ExceptionDispatchInfo? failedBeat = null;
        foreach (var entity in leaving)
        {
            var summon = new MonsterComponentBundle(entity, map.EcsWorld);
            // Summons leave before the map ticks their cards. A late tick can owe the totem its last beat.
            if (summon.VNum == MonsterBundleExtensions.HolyTotem && summon.Summoner() is { IsAlive: true })
            {
                try
                {
                    await buffService.TickAsync(summon);
                }
                catch (Exception error)
                {
                    // Report the failure to the map loop once all due summons have left.
                    failedBeat ??= ExceptionDispatchInfo.Capture(error);
                }
            }

            await summon.DieByOwnHandAsync(buffService, gameEvents);
        }

        failedBeat?.Throw();
    }

    private const int Spread = 3;

    private const int AllySpread = 1;

    // Next to a wall most draws miss; without a few more the summons would pile up on their caster's cell.
    private const int CellAttempts = 5;

    private (short X, short Y) CellNear(Map.Map map, short x, short y, int spread)
    {
        for (var attempt = 0; attempt < CellAttempts; attempt++)
        {
            var cell = ((short)(x + random.Next(-spread, spread + 1)), (short)(y + random.Next(-spread, spread + 1)));
            if (map.IsWalkable(cell.Item1, cell.Item2))
            {
                return cell;
            }
        }

        return (x, y);
    }
}
