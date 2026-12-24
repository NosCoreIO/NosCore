//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerVitalsExtensions
{
    // Fills the two gauges the client draws over the HP and MP bars.
    public static GuriPacket GenerateExtraVitals(this PlayerComponentBundle player) => new()
    {
        Type = GuriPacketType.HPMPBonus,
        Argument = (uint)player.ExtraHp,
        SecondArgument = (uint)player.ExtraMp,
        EntityId = null,
    };

    // Back on their feet where they fell, either with full HP and MP or with one of each. In a run with lives,
    // livesLeft moves the mission window's life marker; the client ignores it while that window is closed.
    public static async Task ReviveInPlaceAsync(this PlayerComponentBundle player, int percent, int livesLeft = 0)
    {
        await player.OnMapAsync(() =>
        {
            player.StandUp(Math.Max(1, player.MaxHp * percent / 100), Math.Max(1, player.MaxMp * percent / 100));
            return Task.CompletedTask;
        });
        await player.TeleportAsync(player.PositionX, player.PositionY);
        if (player.MapInstance is { } mapInstance)
        {
            await mapInstance.SendPacketAsync(player.GenerateRevive(livesLeft));
        }

        await player.SendPacketAsync(player.GenerateStat());
    }

    public static async Task ReviveAsync(this PlayerComponentBundle player, bool fully)
    {
        await player.OnMapAsync(() =>
        {
            player.StandUp(fully ? player.MaxHp : 1, fully ? player.MaxMp : 1);
            return Task.CompletedTask;
        });
        if (player.MapInstance is { } mapInstance)
        {
            await mapInstance.SendPacketAsync(player.GenerateRevive());
        }

        await player.SendPacketAsync(player.GenerateStat());
    }

    // The healed amount floats over the character for everyone on the map; MP has no such number.
    // Each team mate still standing gets teamHp the same way. The mates healed are returned so
    // the caller can redraw their bars.
    public static async Task<IReadOnlyList<Mate>> HealAsync(this PlayerComponentBundle player, IBuffService buffs,
        int hp, int mp, int teamHp = 0)
    {
        var healed = buffs.BlocksHpRecovery(player) ? 0 : Math.Max(Math.Min(player.MaxHp - player.Hp, hp), 0);
        var restored = buffs.BlocksMpRecovery(player) ? 0 : Math.Max(Math.Min(player.MaxMp - player.Mp, mp), 0);
        var mates = teamHp <= 0
            ? []
            : player.Mates.Values
                .Where(m => m.IsTeamMember && m.Entity is { Hp: > 0 } entity && entity.Hp < entity.MaxHp
                    && !buffs.BlocksHpRecovery(entity))
                .ToList();
        if (healed == 0 && restored == 0 && mates.Count == 0)
        {
            return [];
        }

        player.Hp += healed;
        player.Mp += restored;
        if (healed > 0)
        {
            await player.MapInstance.SendPacketAsync(player.GenerateRc(healed));
        }

        foreach (var mate in mates)
        {
            var entity = mate.Entity.GetValueOrDefault();
            var mateHealed = Math.Min(entity.MaxHp - entity.Hp, teamHp);
            entity.Hp += mateHealed;
            await player.MapInstance.SendPacketAsync(entity.GenerateRc(mateHealed));
        }

        await player.SendPacketAsync(player.GenerateStat());
        return mates;
    }
}
