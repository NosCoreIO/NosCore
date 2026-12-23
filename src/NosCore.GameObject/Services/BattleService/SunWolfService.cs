//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Map;

namespace NosCore.GameObject.Services.BattleService;

public interface ISunWolfService
{
    // The wolf the player's skills command appears beside them; a specialist without such skills calls none.
    Task CallAsync(PlayerComponentBundle player);

    Task DismissAsync(PlayerComponentBundle player);

    // What a cast asks of the wolf: 53/21 gives it a skill to cast on the target, 52/41 brings it back if it
    // has fallen, and 52/31 puts a card on it and on its owner.
    Task FollowCastAsync(PlayerComponentBundle player, SkillInfo skill, IAliveEntity? target);

    // Brings the wolves that should be there and takes away those that should not.
    Task TickAsync(MapInstance map);
}

public sealed class SunWolfService(INpcMonsterCatalog npcMonsters, INpcCombatCatalog combatCatalog,
    List<NpcMonsterSkillDto> npcMonsterSkills, IMateStatsService mateStats, IBuffService buffService, IAggroService aggroService,
    IRandomProvider random, IClock clock) : ISunWolfService, ISingletonService
{
    // Shown under the wolf as it takes an order.
    private const ushort OrderEffect = 616;

    // In the traces a wolf that is brought back appears 0.46 to 0.86 seconds after it fell.
    private static readonly Duration ReturnDelay = Duration.FromMilliseconds(500);

    private readonly Dictionary<short, short> _wolfBySkill = npcMonsterSkills
        .GroupBy(s => s.SkillVNum)
        .ToDictionary(g => g.Key, g => g.First().NpcMonsterVNum);

    public async Task CallAsync(PlayerComponentBundle player)
    {
        await DismissAsync(player);
        player.SunWolfVNum = player.Skills.Values
            .SelectMany(s => combatCatalog.GetSkillBCards(s.SkillVNum))
            .Where(card => card.Effect() == BCardEffect.LordHatusSunWolfCommandChance)
            .Select(card => _wolfBySkill.GetValueOrDefault((short)card.SecondData))
            .FirstOrDefault(vnum => vnum != 0);
        if (player.SunWolfVNum != 0)
        {
            await player.OnMapAsync(() => AppearAsync(player, SpawnEffectType.Summon));
        }
    }

    public Task DismissAsync(PlayerComponentBundle player)
    {
        player.SunWolfVNum = 0;
        player.SunWolfReturnsAt = Instant.MinValue;
        return player.SunWolfId == 0 ? Task.CompletedTask : player.OnMapAsync(() => LeaveAsync(player));
    }

    public async Task FollowCastAsync(PlayerComponentBundle player, SkillInfo skill, IAliveEntity? target)
    {
        if (player.SunWolfVNum == 0)
        {
            return;
        }

        foreach (var card in skill.BCards)
        {
            switch (card.Effect())
            {
                case BCardEffect.LordHatusSunWolfCommandChance when target is { IsAlive: true } && random.RollsPercent(card.FirstData):
                    await OrderAsync(player, (short)card.SecondData, target);
                    break;
                case BCardEffect.BossMonstersSkillSunWolfResurrected:
                    await player.OnMapAsync(() => BringBackAsync(player, card.FirstData));
                    break;
            }
        }

        foreach (var card in skill.BCards.Where(card =>
            card.Effect() == BCardEffect.BossMonstersSkillSunWolfAndCasterBuffChance && random.RollsPercent(card.FirstData)))
        {
            BCardDto[] shared = [new()
            {
                Type = BCardEffect.BuffChanceCausing.Type(),
                SubType = BCardEffect.BuffChanceCausing.SubType(),
                FirstData = 100,
                SecondData = card.SecondData,
            }];
            await buffService.InflictCardsAsync(player, player, shared);
            if (player.LivingSunWolf() is { } wolf)
            {
                await buffService.InflictCardsAsync(wolf, player, shared);
            }
        }
    }

    public async Task TickAsync(MapInstance map)
    {
        var world = map.EcsWorld;
        foreach (var entity in SunWolfSystem.Abandoned(world))
        {
            await RemoveAsync(map, new NpcComponentBundle(entity, world));
        }

        foreach (var entity in SunWolfSystem.Owners(world))
        {
            await TickOwnerAsync(map, new PlayerComponentBundle(entity, world));
        }
    }

    private async Task TickOwnerAsync(MapInstance map, PlayerComponentBundle player)
    {
        if (!player.IsAlive)
        {
            // A fallen wolf gets up with its owner.
            player.SunWolfReturnsAt = Instant.MinValue;
        }

        var wolf = player.SunWolfId == 0 ? null : map.GetNpcById(player.SunWolfId);
        if (wolf is { IsAlive: false } fallen)
        {
            map.RemoveNpc(fallen);
            player.SunWolfId = 0;
            player.SunWolfReturnsAt = !player.IsAlive ? Instant.MinValue
                : buffService.HasEffect(player, BCardEffect.BossMonstersSkillSunWolfResurrected) ? clock.GetCurrentInstant() + ReturnDelay
                : Instant.MaxValue;
        }
        else if (wolf is { } living)
        {
            if (player.IsVehicled)
            {
                await LeaveAsync(player);
            }
            else if (living.Level != player.Level)
            {
                Grow(living, player.Level);
            }
        }
        else if (player is { IsAlive: true, IsChangingMapInstance: false })
        {
            await AppearAsync(player, SpawnEffectType.NoEffect);
        }
    }

    private async Task AppearAsync(PlayerComponentBundle player, SpawnEffectType spawnEffect, int hpPercent = 100)
    {
        if (player.IsVehicled || clock.GetCurrentInstant() < player.SunWolfReturnsAt || player.MapInstance is not { } map
            || npcMonsters.GetNpcMonster(player.SunWolfVNum) is not { } kind)
        {
            return;
        }

        var (x, y) = MatePlacement.Beside(player, map.Map);
        var wolf = map.SummonNpc(mateStats.Grown(kind, player.Level), x, y);
        wolf.World.AddComponent(wolf.Entity, new SummonerComponent(player.Entity, true, null));
        wolf.World.AddComponent(wolf.Entity, new SunWolfOrderComponent(null));
        wolf.Level = player.Level;
        wolf.Hp = wolf.MaxHp * hpPercent / 100;
        player.SunWolfId = (int)wolf.VisualId;

        var packet = wolf.GenerateIn();
        if (packet.InNonPlayerSubPacket is { } nonPlayer)
        {
            nonPlayer.SpawnEffect = spawnEffect;
        }

        await map.SendPacketAsync(packet);
    }

    private Task BringBackAsync(PlayerComponentBundle player, int hpPercent)
    {
        if (player.LivingSunWolf() != null)
        {
            return Task.CompletedTask;
        }

        if (player.MapInstance?.GetNpcById(player.SunWolfId) is { } fallen)
        {
            player.MapInstance.RemoveNpc(fallen);
        }

        player.SunWolfReturnsAt = Instant.MinValue;
        return AppearAsync(player, SpawnEffectType.Summon, hpPercent);
    }

    private async Task OrderAsync(PlayerComponentBundle player, short skillVNum, IAliveEntity target)
    {
        if (player.LivingSunWolf() is not { } wolf || wolf.MapInstance is not { } map)
        {
            return;
        }

        wolf.Order(skillVNum);
        aggroService.Taunt(wolf, target);
        await map.SendPacketAsync(new GroundEffectPacket
        {
            Effect = OrderEffect,
            XYCoordinates = wolf.VisualId.ToString(),
            MapX = (ushort)wolf.PositionX,
            MapY = (ushort)wolf.PositionY,
        });
    }

    private void Grow(NpcComponentBundle wolf, byte level)
    {
        if (npcMonsters.GetNpcMonster(wolf.VNum) is not { } kind)
        {
            return;
        }

        var grown = mateStats.Grown(kind, level);
        wolf.NpcMonster = grown;
        wolf.Level = level;
        (wolf.MaxHp, wolf.MaxMp) = (grown.MaxHp, grown.MaxMp);
    }

    private static async Task LeaveAsync(PlayerComponentBundle player)
    {
        if (player.MapInstance is { } map && map.GetNpcById(player.SunWolfId) is { } wolf)
        {
            await RemoveAsync(map, wolf);
        }

        player.SunWolfId = 0;
    }

    private static async Task RemoveAsync(MapInstance map, NpcComponentBundle wolf)
    {
        var gone = wolf.GenerateOut();
        if (map.RemoveNpc(wolf))
        {
            await map.SendPacketAsync(gone);
        }
    }
}
