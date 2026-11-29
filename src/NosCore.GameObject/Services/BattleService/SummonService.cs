//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Map;

namespace NosCore.GameObject.Services.BattleService;

public interface ISummonService
{
    // Spawns, within a few cells of the source, every monster its summon cards call for.
    Task SummonAsync(IAliveEntity source, IEnumerable<BCardDto> cards);

    // Type 38 subtypes 1 and 2 on a monster's own cards: its monsters come out once its MP runs out.
    Task SummonOutOfMpAsync(MonsterComponentBundle monster);

    // Type 77 subtype 1 on an attacker's own cards: on a lucky attack it calls monsters that fight on its side.
    Task SummonAlliesAsync(IAliveEntity attacker);

    // Type 69 subtype 1 on a skill: on a lucky cast it drops a monster on the caster's cell that fights on the caster's side.
    Task SetTrapsAsync(IAliveEntity caster, IEnumerable<BCardDto> cards);

    // Type 48 subtype 2 on a skill: plants that many mines next to the caster, fighting on its side.
    Task PlantMinesAsync(IAliveEntity caster, IEnumerable<BCardDto> cards);

    // Type 77 subtype 2 on a summon's death cards: its summoner gets that share of its maximum HP back.
    Task ReturnHpToSummonerAsync(MonsterComponentBundle summon);

    // Takes the dead summons off the map and makes those whose time is up disappear.
    Task TickAsync(MapInstance map);
}

public sealed class SummonService(INpcMonsterCatalog npcMonsters, IRandomProvider random, INpcCombatCatalog combatCatalog,
    IClock clock, IBuffService buffService, IGameEventDispatcher gameEvents, ISessionRegistry sessionRegistry)
    : ISummonService, ISingletonService
{
    // A packet trace of 56 such attacks shows one, two or three allies about as often each.
    private const int MostAlliesPerAttack = 3;

    // In the trace an ally that never attacks dies by its own hand about five seconds after it appears.
    private static readonly Duration AllyLifetime = Duration.FromSeconds(5);

    // Drawn twice from the summon to its summoner as the HP flows back.
    private const int ReturnHpEffect = 4328;

    public Task SummonAsync(IAliveEntity source, IEnumerable<BCardDto> cards) => SpawnAsync(source, cards, card => card.Effect() switch
    {
        BCardEffect.SummonsSummonUponDeath or BCardEffect.SummonsSummons => card.FirstData,
        BCardEffect.SummonsSummonUponDeathChance or BCardEffect.SummonsSummonningChance
            or BCardEffect.SummonSkillCallAdd or BCardEffect.SummonSkillCallSecondAdd
            => random.Next(0, 100) < card.FirstData ? 1 : 0,
        _ => 0,
    });

    public Task SummonOutOfMpAsync(MonsterComponentBundle monster) => monster.NpcMonster is not { } kind
        ? Task.CompletedTask
        : SpawnAsync(monster, combatCatalog.GetNpcBCards(kind.NpcMonsterVNum), card => card.Effect() switch
        {
            BCardEffect.CountSummon => card.FirstData,
            BCardEffect.CountSummonChance => random.Next(0, 100) < card.FirstData ? 1 : 0,
            _ => 0,
        });

    private Task SpawnAsync(IAliveEntity source, IEnumerable<BCardDto> cards, Func<BCardDto, int> countOf)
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
                var (x, y) = CellNear(map.Map, source.PositionX, source.PositionY, Spread);
                var monster = map.SpawnMonster(npcMonster, x, y, true);
                await map.SendPacketAsync(monster.GenerateIn());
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

    public Task SetTrapsAsync(IAliveEntity caster, IEnumerable<BCardDto> cards)
    {
        var traps = cards
            .Where(card => card.Effect() == BCardEffect.FalconSkillCausingChanceLocation
                && random.Next(0, 100) < card.FirstData)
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
                await SpawnAllyAsync(map, caster, npcMonster, caster.PositionX, caster.PositionY);
            }
        });
    }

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

    private async Task SpawnAllyAsync(MapInstance map, IAliveEntity summoner, NpcMonsterDto npcMonster, short x, short y)
    {
        var monster = map.SpawnMonster(npcMonster, x, y, false);
        monster.Level = summoner.Level;
        monster.World.AddComponent(monster.Entity, new SummonerComponent(summoner.Handle, summoner.FightsForPlayers(),
            npcMonster.DisappearAfterSeconds ? clock.GetCurrentInstant().Plus(AllyLifetime) : null));
        await map.SendPacketAsync(monster.GenerateIn());
    }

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

        await map.SendPacketAsync(new RcPacket
        {
            VisualType = summoner.VisualType,
            VisualId = summoner.VisualId,
            HealAmount = healed,
        });
        await ShowHpAsync(summoner);
    }

    private Task ShowHpAsync(IAliveEntity entity) => entity switch
    {
        PlayerComponentBundle player => player.SendPacketAsync(player.GenerateStat()),
        MateComponentBundle mate when sessionRegistry.TryGetCharacter(s => s.CharacterId == mate.OwnerId, out var owner)
            => owner.SendPacketAsync(mate.Mate.GeneratePst()),
        _ => Task.CompletedTask,
    };

    public async Task TickAsync(MapInstance map)
    {
        var (dead, leaving) = SummonSystem.TakeDue(map.EcsWorld, clock.GetCurrentInstant());
        foreach (var entity in dead)
        {
            map.RemoveMonster(new MonsterComponentBundle(entity, map.EcsWorld));
        }

        foreach (var entity in leaving)
        {
            await new MonsterComponentBundle(entity, map.EcsWorld).DieByOwnHandAsync(buffService, gameEvents);
        }
    }

    private const int Spread = 3;

    private const int AllySpread = 1;

    private (short X, short Y) CellNear(Map.Map map, short x, short y, int spread)
    {
        var cell = ((short)(x + random.Next(-spread, spread + 1)), (short)(y + random.Next(-spread, spread + 1)));
        return map.IsWalkable(cell.Item1, cell.Item2) ? cell : (x, y);
    }
}
