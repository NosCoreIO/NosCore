//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;
using static NosCore.GameObject.Services.RainbowBattleService.RainbowBattleRules;

namespace NosCore.GameObject.Services.RainbowBattleService
{
    // What players do inside a battle under way: capture a crystal, free a frozen teammate, fall.
    public interface IRainbowBattleFieldService
    {
        // The client sends a click on a crystal or on a teammate as an attack. True when the click
        // was one of those and must not be fought: it starts a capture or a rescue instead.
        Task<bool> TakeOverAttackAsync(PlayerComponentBundle player, IAliveEntity target);

        Task CompleteCaptureAsync(PlayerComponentBundle player, int crystalId);

        Task CompleteRescueAsync(PlayerComponentBundle player, long frozenId);

        Task PlayerDownAsync(PlayerComponentBundle player, IAliveEntity? killer);
    }

    public sealed class RainbowBattleFieldService(IScriptedInstanceService scriptedInstanceService, ISessionRegistry sessionRegistry,
        IClock clock) : IRainbowBattleFieldService
    {
        public async Task<bool> TakeOverAttackAsync(PlayerComponentBundle player, IAliveEntity target)
        {
            if (Battle(player) is not { } battle || player.RainbowBattleTeam is not { } team)
            {
                return false;
            }

            switch (target)
            {
                case NpcComponentBundle crystal when SizeOf(crystal.NpcMonster.Role) != null:
                    if (player.RainbowBattleThawsAt == null && battle.Host.CanCapture(crystal.VisualId, team))
                    {
                        await StartCaptureAsync(player, crystal);
                    }
                    return true;
                case PlayerComponentBundle frozen when frozen.RainbowBattleThawsAt != null && frozen.RainbowBattleTeam == team:
                    if (player.RainbowBattleThawsAt == null && frozen.MapInstance?.MapInstanceId == player.MapInstance?.MapInstanceId)
                    {
                        await StartRescueAsync(player, frozen);
                    }
                    return true;
                default:
                    return false;
            }
        }

        private Task StartCaptureAsync(PlayerComponentBundle player, NpcComponentBundle crystal) =>
            player.StartDelayAsync(new DelayPacket
            {
                Delay = (short)CaptureTime.TotalMilliseconds,
                Type = DelayPacketType.InUse,
                Packet = new ClientGuriPacket
                {
                    Type = GuriPacketType.RainbowBattleCapture,
                    Argument = (int)crystal.VisualId,
                },
            }, crystal.VisualId, clock.GetCurrentInstant());

        public Task CompleteCaptureAsync(PlayerComponentBundle player, int crystalId)
        {
            if (Battle(player) is not { } battle || player.MapInstance.GetNpcById(crystalId) is not { } crystal
                || !player.TryCompleteDelay(DelayPacketType.InUse, crystal.VisualId, clock.GetCurrentInstant()))
            {
                return Task.CompletedTask;
            }

            return battle.Run.RunHostAsync(() => battle.Host.CaptureAsync(battle.Run, player, crystal));
        }

        private Task StartRescueAsync(PlayerComponentBundle player, PlayerComponentBundle frozen) =>
            player.StartDelayAsync(new DelayPacket
            {
                Delay = (short)RescueTime.TotalMilliseconds,
                Type = DelayPacketType.UnFreeze,
                Packet = new ClientGuriPacket
                {
                    Type = GuriPacketType.RainbowBattleUnfreeze,
                    Argument = (int)frozen.CharacterId,
                },
            }, frozen.CharacterId, clock.GetCurrentInstant());

        public Task CompleteRescueAsync(PlayerComponentBundle player, long frozenId)
        {
            if (Battle(player) is not { } battle
                || sessionRegistry.GetSessionByCharacterId(frozenId) is not { HasPlayerEntity: true } frozen
                || !player.TryCompleteDelay(DelayPacketType.UnFreeze, frozenId, clock.GetCurrentInstant()))
            {
                return Task.CompletedTask;
            }

            return battle.Run.RunHostAsync(() => battle.Host.RescueAsync(battle.Run, player, frozen.Character));
        }

        public async Task PlayerDownAsync(PlayerComponentBundle player, IAliveEntity? killer)
        {
            if (Battle(player) is not { } battle)
            {
                return;
            }

            if (killer.ControllingPlayer(sessionRegistry) is { } enemy && enemy.CharacterId != player.CharacterId && enemy.RainbowBattleTeam != null)
            {
                await battle.Run.RunHostAsync(() => battle.Host.DefeatedAsync(battle.Run, enemy));
            }

            await battle.Run.PlayerDownAsync(player);
        }

        private (ScriptedInstanceRun Run, RainbowBattleRunHost Host)? Battle(PlayerComponentBundle player) =>
            player.MapInstance is { MapInstanceType: MapInstanceType.RainbowBattleInstance } room
            && scriptedInstanceService.GetRun(room.MapInstanceId) is { Host: RainbowBattleRunHost host } run
                ? (run, host)
                : null;
    }
}
