//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;

namespace NosCore.GameObject.Messaging.Handlers.TimeSpace
{
    [UsedImplicitly]
    public sealed class TimeSpaceProgressHandler(IScriptedInstanceService scriptedInstanceService)
    {
        [UsedImplicitly]
        public async Task Handle(EntityDiedEvent evt)
        {
            await VictimFellAsync(evt);
            if (evt.Victim is not MonsterComponentBundle
                && evt.Killer is MonsterComponentBundle { KillStep: { } killStep, MapInstance: { } map }
                && scriptedInstanceService.GetRun(map.MapInstanceId) is { } run)
            {
                await run.RunStepAsync(map.MapInstanceId, killStep);
            }
        }

        private Task VictimFellAsync(EntityDiedEvent evt)
        {
            if (evt.Victim is NpcComponentBundle { MapInstance: { } npcMap } npc)
            {
                return scriptedInstanceService.GetRun(npcMap.MapInstanceId) is { } npcRun
                    ? NpcFellAsync(npcRun, npcMap.MapInstanceId, npc.VisualId, npc.VNum, npc.IsProtected, npc.DeathStep)
                    : Task.CompletedTask;
            }

            // A summon is no monster of the room: it neither counts as killed nor keeps the room open.
            if (evt.Victim is not MonsterComponentBundle { MapInstance: { } mapInstance } monster || monster.IsSummoned())
            {
                return Task.CompletedTask;
            }

            var run = scriptedInstanceService.GetRun(mapInstance.MapInstanceId);
            return run == null
                ? Task.CompletedTask
                : run.MonsterKilledAsync(mapInstance.MapInstanceId, monster.VNum, monster.IsBonus, monster.DeathStep,
                    evt.Killer is MonsterComponentBundle killer && !killer.FightsForPlayers() ? null : evt.KillerLevel, monster.VisualId,
                    evt.Killer.ControllingCharacterId(), monster.IsTarget, new Spot(monster.PositionX, monster.PositionY));
        }

        // Every NPC that falls counts as lost. A protected NPC's fall fails the run, which takes the
        // place of its death step; any other NPC runs its own.
        private static async Task NpcFellAsync(ScriptedInstanceRun run, Guid mapInstanceId, long npcId, short vNum, bool isProtected,
            Action<IInstanceRun>? deathStep)
        {
            await run.NpcFellAsync(mapInstanceId, npcId, vNum);
            if (isProtected)
            {
                await run.ProtectedNpcFellAsync(mapInstanceId);
            }
            else if (deathStep != null)
            {
                await run.RunStepAsync(mapInstanceId, deathStep);
            }
        }

        // The thresholds a hit crossed are taken from the HP that hit left, so a later hit that has
        // already landed, or killed the monster, cannot hide them.
        [UsedImplicitly]
        public Task Handle(EntityDamagedEvent evt)
        {
            if (evt.Target is not MonsterComponentBundle { MapInstance: { } mapInstance } monster)
            {
                return Task.CompletedTask;
            }

            if (evt.Killed || (monster.HitStep == null && monster.HpThresholds.Count == 0)
                || scriptedInstanceService.GetRun(mapInstance.MapInstanceId) is not { } run)
            {
                return Task.CompletedTask;
            }

            var thresholds = monster.HpThresholds;
            var crossed = thresholds.Where(t => (long)evt.HpLeft * 100 < (long)t.Percent * monster.MaxHp).ToList();
            if (crossed.Count > 0)
            {
                monster.HpThresholds = thresholds.Except(crossed).ToList();
            }

            var at = new Spot(monster.PositionX, monster.PositionY);
            return run.MonsterHitAsync(mapInstance.MapInstanceId, monster.HitStep,
                crossed.Select(t => (Action<IInstanceRun>)(r => t.Step(r, at))).ToList());
        }

        [UsedImplicitly]
        public Task Handle(MonstersCalledEvent evt) =>
            evt.Caller.MapInstance is { } map && scriptedInstanceService.GetRun(map.MapInstanceId) is { } run
                ? run.MonstersCalledAsync(map.MapInstanceId, evt.Count)
                : Task.CompletedTask;

        [UsedImplicitly]
        public Task Handle(ItemsReceivedEvent evt)
        {
            if (evt.PlayerHasLeft || evt.Character.MapInstance is not { } mapInstance)
            {
                return Task.CompletedTask;
            }

            return scriptedInstanceService.GetRun(mapInstance.MapInstanceId)?.ItemCollectedAsync(mapInstance.MapInstanceId, evt.VNum, evt.Amount)
                ?? Task.CompletedTask;
        }

        [UsedImplicitly]
        public Task Handle(MapInstanceEnteredEvent evt)
        {
            var run = scriptedInstanceService.GetRun(evt.MapInstance.MapInstanceId);
            return run == null
                ? Task.CompletedTask
                : run.EnteredAsync(evt.ClientSession, evt.MapInstance.MapInstanceId);
        }
    }
}
