//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.PathFinder.Interfaces;

namespace NosCore.GameObject.Services.BattleService.MonsterBehaviours;

// A quest-giving monster stands on the spot a hunt quest sends the player to. While someone holding
// that quest stands next to it, it casts its basic attack on them without harm and, once the wave it
// called up for them is gone, calls up the next one. It does nothing else.
public sealed class QuestGiverBehaviour(
    ISessionRegistry sessionRegistry,
    IHeuristic distanceCalculator,
    INpcMonsterCatalog npcMonsters,
    INpcCombatCatalog combatCatalog,
    ISkillCatalog skillCatalog,
    IRandomProvider random,
    IClock clock) : IMonsterBehaviour
{
    private const int CallRange = 2;

    private const int WaveSpread = 2;

    private const int CooldownStepMs = 200;

    public int Order => 150;

    public async ValueTask<BehaviourOutcome> RunAsync(INonPlayableEntity entity, IAliveEntity? target)
    {
        if (entity.NpcMonster.SummonsForQuestId is not { } questId)
        {
            return BehaviourOutcome.PassOn(target);
        }

        var map = entity.MapInstance;
        var now = clock.GetCurrentInstant();
        if (map == null || map.EcsWorld.TryGetComponent<QuestGiverComponent>(entity.Entity) is { } giver && giver.NextCallAt > now)
        {
            return BehaviourOutcome.Driven;
        }

        var called = false;
        foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(entity.MapInstanceId))
        {
            if (!session.HasPlayerEntity) continue;
            var player = session.Character;
            if (!player.IsAlive || !HoldsUnfinished(player, questId)
                || distanceCalculator.GetDistance((entity.PositionX, entity.PositionY), (player.PositionX, player.PositionY)) > CallRange)
            {
                continue;
            }

            called = true;
            await map.SendPacketAsync(Cast(entity, player));
            if (!HasLivingWave(map, entity, player.CharacterId))
            {
                await CallWaveAsync(map, entity, player.CharacterId);
            }
        }

        if (called)
        {
            var next = new QuestGiverComponent(now.Plus(Duration.FromMilliseconds(Math.Max(1, (int)entity.NpcMonster.BasicCooldown) * CooldownStepMs)));
            if (map.EcsWorld.HasComponent<QuestGiverComponent>(entity.Entity))
            {
                map.EcsWorld.SetComponent(entity.Entity, next);
            }
            else
            {
                map.EcsWorld.AddComponent(entity.Entity, next);
            }
        }

        return BehaviourOutcome.Driven;
    }

    private static bool HoldsUnfinished(PlayerComponentBundle player, short questId) =>
        player.Quests.Values.Any(q => q.QuestId == questId && q.CompletedOn == null && !q.AreObjectivesComplete());

    // Dead members of an earlier wave are taken off the map on the way.
    private static bool HasLivingWave(MapInstance map, INonPlayableEntity giver, long characterId)
    {
        var living = false;
        foreach (var monster in map.EnumerateMonsters())
        {
            if (map.EcsWorld.TryGetComponent<QuestWaveComponent>(monster.Entity) is not { } wave
                || wave.Giver != giver.Entity || wave.CharacterId != characterId)
            {
                continue;
            }

            if (monster.IsAlive)
            {
                living = true;
            }
            else
            {
                map.RemoveMonster(monster);
            }
        }

        return living;
    }

    private async Task CallWaveAsync(MapInstance map, INonPlayableEntity giver, long characterId)
    {
        if (npcMonsters.GetNpcMonster((short)giver.NpcMonster.SpawnMobOrColor) is not { } kind)
        {
            return;
        }

        for (var i = 0; i < Math.Max(1, (int)giver.NpcMonster.QuestWaveSize); i++)
        {
            var x = (short)(giver.PositionX + random.Next(-WaveSpread, WaveSpread + 1));
            var y = (short)(giver.PositionY + random.Next(-WaveSpread, WaveSpread + 1));
            if (!map.Map.IsWalkable(x, y))
            {
                (x, y) = (giver.PositionX, giver.PositionY);
            }

            var monster = map.SpawnMonster(kind, x, y, true);
            map.EcsWorld.AddComponent(monster.Entity, new QuestWaveComponent(giver.Entity, characterId));
            await map.SendPacketAsync(monster.GenerateIn());
        }
    }

    private SuPacket Cast(INonPlayableEntity giver, PlayerComponentBundle player)
    {
        var basic = combatCatalog.GetSkills(giver.NpcMonster.NpcMonsterVNum).FirstOrDefault(s => s.IsBasicAttack);
        var skill = basic == null ? null : skillCatalog.GetSkill(basic.SkillVNum);
        return new SuPacket
        {
            VisualType = giver.VisualType,
            VisualId = giver.VisualId,
            TargetVisualType = player.VisualType,
            TargetId = player.VisualId,
            SkillVnum = skill?.SkillVNum ?? 0,
            SkillCooldown = giver.NpcMonster.BasicCooldown,
            AttackAnimation = skill?.AttackAnimation ?? 0,
            SkillEffect = skill?.Effect,
            TargetIsAlive = true,
            HpPercentage = player.MaxHp > 0 ? (byte)(player.Hp * 100 / player.MaxHp) : (byte)0,
            Damage = 0,
            HitMode = SuPacketHitMode.NoDamageSuccess,
            TargetCurrentHp = player.Hp,
            TargetMaxHp = player.MaxHp,
        };
    }
}
