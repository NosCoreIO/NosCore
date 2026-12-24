//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SpeedCalculationService;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

public sealed class MonsterModeService(INpcCombatCatalog catalog, IBuffService buffService,
    ISpeedCalculationService speedCalculationService, ITargetResolver targetResolver) : IMonsterModeService, ISingletonService
{
    public async Task TickAsync(MapInstance mapInstance)
    {
        foreach (var monster in mapInstance.EnumerateMonsters())
        {
            if (monster is { IsAlive: true, NpcMonster: { AlwaysActive: false, RangeThreshold: > 0, HpThreshold: > 0, CModeVNum: > 0 } })
            {
                await FollowEnemiesAsync(mapInstance, monster);
                continue;
            }

            if (!monster.IsAlive || monster.NpcMonster is not { AlwaysActive: true } npcMonster)
            {
                continue;
            }

            if (monster.Morph != 0)
            {
                var speed = speedCalculationService.CalculateSpeed(monster);
                if (monster.Speed != speed)
                {
                    monster.Speed = speed;
                }
            }

            var cards = catalog.GetModeBCards(npcMonster.NpcMonsterVNum)
                .Where(c => c.Effect() == BCardEffect.BuffChanceCausing)
                .ToList();
            if (cards.Count == 0 || cards.All(c => buffService.HasBuff(monster, (short)c.SecondData)))
            {
                continue;
            }

            await buffService.InflictCardsAsync(monster, monster, cards);
        }
    }

    // A wounded turtle stays in its shell while an enemy is within its range and comes out once none is.
    private Task FollowEnemiesAsync(MapInstance map, MonsterComponentBundle monster)
    {
        var kind = monster.NpcMonster;
        var hides = (long)monster.Hp * 100 < (long)kind.HpThreshold * monster.MaxHp
            && targetResolver.ResolveAround(monster, map, kind.RangeThreshold).Count > 0;
        return hides == (monster.Morph != 0) ? Task.CompletedTask
            : hides ? TakeLookAsync(monster)
            : DropLookAsync(monster);
    }

    public Task TakeLookAsync(MonsterComponentBundle monster) =>
        ShowAsync(monster, monster.NpcMonster.CModeVNum, monster.NpcMonster.CModeVNum);

    public Task DropLookAsync(MonsterComponentBundle monster) => ShowAsync(monster, 0, NoLook);

    private const int NoLook = -1;

    private Task ShowAsync(MonsterComponentBundle monster, short morph, int look)
    {
        monster.Morph = morph;
        monster.Speed = speedCalculationService.CalculateSpeed(monster);
        return monster.MapInstance.SendPacketAsync(new CModePacket
        {
            VisualType = VisualType.Monster,
            VisualId = monster.VisualId,
            Morph = look,
        });
    }
}
