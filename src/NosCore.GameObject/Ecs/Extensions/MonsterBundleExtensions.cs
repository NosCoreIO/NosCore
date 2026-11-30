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
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Shared.Enumerations;
using NosCore.Packets.ServerPackets.Visibility;

namespace NosCore.GameObject.Ecs.Extensions;

public static class MonsterBundleExtensions
{
    public static void Respawn(this MonsterComponentBundle monster)
    {
        monster.Hp = monster.MaxHp;
        monster.Mp = monster.MaxMp;
        monster.PositionX = monster.FirstX;
        monster.PositionY = monster.FirstY;
        monster.HitList.Clear();
        // Last: whoever sees it alive must already find it whole and at its spawn point.
        monster.IsAlive = true;
    }

    public static InPacket GenerateIn(this MonsterComponentBundle monster) =>
        monster.GenerateIn(SpawnEffectType.Summon, monster.Dialog ?? 0);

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

            monster.Hp = 0;
            monster.IsAlive = false;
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

    public static RbossPacket GenerateRboss(this MonsterComponentBundle monster) => new()
    {
        VisualType = VisualType.Monster,
        VisualId = monster.VisualId,
        CurrentHp = monster.IsAlive ? monster.Hp : 0,
        MaxHp = monster.MaxHp,
        VNum = monster.VNum
    };
}
