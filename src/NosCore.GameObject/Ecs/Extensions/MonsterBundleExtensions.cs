//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Ecs.Components;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Ecs.Extensions;

public static class MonsterBundleExtensions
{
    public const short AuraDelayMilliseconds = 5000;

    // A monster whose mode is always on, such as a Ginseng (284), is already in its mode look when it appears.
    // One whose mode look is its own look shows nothing different.
    public static short SpawnLook(NpcMonsterDto npcMonster) =>
        npcMonster is { AlwaysActive: true, CModeVNum: > 0 } && npcMonster.CModeVNum != npcMonster.IconId
            ? npcMonster.CModeVNum
            : (short)0;

    public static void Respawn(this MonsterComponentBundle monster, (short X, short Y) at)
    {
        monster.Hp = monster.MaxHp;
        monster.Mp = monster.MaxMp;
        monster.PositionX = at.X;
        monster.PositionY = at.Y;
        monster.HitList.Clear();
        monster.FirstHitCharacterId = null;
        monster.Morph = SpawnLook(monster.NpcMonster);
        // Last: whoever sees it alive must already find it whole and at its spawn point.
        monster.IsAlive = true;
    }

    // The monster gives way on its cell to one of another kind, which keeps what the script asked of it.
    public static async Task TransformAsync(this MonsterComponentBundle monster, MapInstance map,
        NpcMonsterDto into, bool isObjective = false)
    {
        monster.IsAlive = false;
        await map.SendPacketAsync(monster.GenerateOut());
        var transformed = map.SummonMonster(into, monster.PositionX, monster.PositionY, monster.IsHostile);
        transformed.DeathStep = monster.DeathStep;
        transformed.IsTarget = monster.IsTarget;
        transformed.IsObjective = isObjective;
        await map.SendPacketAsync(transformed.GenerateIn());
    }

    // The sound a script gave one of the monster's skills, for the start of its cast or for its blow.
    public static GuriPacket? SkillSound(this MonsterComponentBundle monster, short skillVNum, bool atBlow) =>
        monster.SkillSounds?.GetValueOrDefault(skillVNum) is { } sounds && (atBlow ? sounds.AtBlow : sounds.AtCast) is { } sound
            ? new GuriPacket
            {
                Type = GuriPacketType.AfterSumming,
                Argument = (uint)monster.VisualType,
                EntityId = monster.VisualId,
                Value = (uint)sound,
                SecondValue = 0
            }
            : null;

    // Shown dying by its own hand. Nobody killed it, so nobody is rewarded for it.
    public static async Task DieByOwnHandAsync(this MonsterComponentBundle monster, IBuffService buffService,
        IGameEventDispatcher gameEvents)
    {
        if (!monster.IsAlive || monster.MapInstance is not { } map)
        {
            return;
        }

        var died = await monster.OnMapAsync(async () =>
        {
            if (!monster.IsAlive)
            {
                return false;
            }

            monster.Update(static (ref HealthComponent health) =>
            {
                health.Hp = 0;
                health.IsAlive = false;
            });
            await buffService.ClearAsync(monster);
            await map.SendPacketAsync(new DiePacket
            {
                VisualType = monster.VisualType,
                VisualId = monster.VisualId,
                TargetVisualType = monster.VisualType,
                TargetId = monster.VisualId,
            });
            return true;
        });
        if (died)
        {
            await gameEvents.RaiseAsync(new EntityDiedEvent(monster, monster, new Dictionary<Arch.Core.Entity, int>()));
        }
    }
}
