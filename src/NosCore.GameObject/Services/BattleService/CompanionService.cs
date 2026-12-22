//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;

namespace NosCore.GameObject.Services.BattleService;

public interface ICompanionService
{
    // Brings out the monster the character's specialist skills give orders to, unless it is out already.
    Task CallAsync(PlayerComponentBundle character);

    Task DismissAsync(PlayerComponentBundle character, MapInstance map);

    // What a skill of the character does to or through its companion.
    Task FollowCastAsync(PlayerComponentBundle character, IAliveEntity target, IReadOnlyList<BCardDto> skillBCards);
}

public sealed class CompanionService(INpcMonsterCatalog npcMonsters, INpcCombatCatalog combatCatalog, IMateStatsService mateStats,
    IBuffService buffService, IAggroService aggroService, IRandomProvider random) : ICompanionService, ISingletonService
{
    private const int FullHp = 100;

    public Task CallAsync(PlayerComponentBundle character) => BringOutAsync(character, FullHp);

    private Task BringOutAsync(PlayerComponentBundle character, int hpPercent)
    {
        if (!character.UseSp || KindFor(character) is not { } kind || character.MapInstance == null)
        {
            return Task.CompletedTask;
        }

        return character.OnMapAsync(async () =>
        {
            if (character.MapInstance is not { } map || character.Companion() != null)
            {
                return;
            }

            var stats = mateStats.Grow(kind, character.Level);
            await map.SpawnAllyAsync(character, kind, character.PositionX, character.PositionY, isMoving: true,
                prepare: monster =>
                {
                    monster.World.AddComponent(monster.Entity, new CompanionComponent(character.CharacterId, stats));
                    monster.MaxHp = stats.MaxHp;
                    monster.MaxMp = stats.MaxMp;
                    monster.Hp = stats.MaxHp * hpPercent / 100;
                    monster.Mp = stats.MaxMp;
                });
        });
    }

    public Task DismissAsync(PlayerComponentBundle character, MapInstance map) => map.Executor.RunAsync(async () =>
    {
        if (CompanionSystem.LivingCompanionOf(map.EcsWorld, character.CharacterId) is not { } entity)
        {
            return;
        }

        var companion = new MonsterComponentBundle(entity, map.EcsWorld);
        await map.SendPacketAsync(companion.GenerateOut());
        map.RemoveMonster(companion);
    });

    public async Task FollowCastAsync(PlayerComponentBundle character, IAliveEntity target, IReadOnlyList<BCardDto> skillBCards)
    {
        foreach (var card in skillBCards)
        {
            switch (card.Effect())
            {
                case BCardEffect.BossMonstersSkillSunWolfResurrected:
                    await BringOutAsync(character, card.FirstData);
                    break;
                case BCardEffect.BossMonstersSkillSunWolfAndCasterBuffChance:
                    await ShareAsync(character, card);
                    break;
                case BCardEffect.LordHatusSunWolfCommandChance when random.RollsPercent(card.FirstData):
                    await OrderAsync(character, target, (short)card.SecondData);
                    break;
            }
        }
    }

    private async Task ShareAsync(PlayerComponentBundle character, BCardDto card)
    {
        BCardDto[] shared =
        [
            new()
            {
                Type = BCardEffect.BuffChanceCausing.Type(),
                SubType = BCardEffect.BuffChanceCausing.SubType(),
                FirstData = card.FirstData,
                SecondData = card.SecondData,
            },
        ];
        await buffService.InflictCardsAsync(character, character, shared);
        if (character.Companion() is { } companion)
        {
            await buffService.InflictCardsAsync(companion, character, shared);
        }
    }

    private Task OrderAsync(PlayerComponentBundle character, IAliveEntity target, short skillVNum) => character.OnMapAsync(() =>
    {
        if (target.IsAlive && character.Companion() is { } companion && Hostility.AreEnemies(companion, target))
        {
            aggroService.Taunt(companion, target);
            companion.OrderedSkill = skillVNum;
        }

        return Task.CompletedTask;
    });

    // The specialist's data names no monster, only the skills it orders one to cast.
    private NpcMonsterDto? KindFor(PlayerComponentBundle character) => character.Skills.Values
        .Where(s => s.Skill.IsSpecialist())
        .SelectMany(s => combatCatalog.GetSkillBCards(s.Skill.SkillVNum))
        .Where(b => b.Effect() == BCardEffect.LordHatusSunWolfCommandChance)
        .Select(b => combatCatalog.GetMonsterWithSkill((short)b.SecondData))
        .OfType<short>()
        .Select(vnum => npcMonsters.GetNpcMonster(vnum))
        .FirstOrDefault(kind => kind != null);
}
