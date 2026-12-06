//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Networking;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // The weapon shell options that give back HP, MP or SP points to whoever lands the killing blow
    // on a monster.
    [UsedImplicitly]
    public sealed class ShellKillRecoveryHandler(IEquipmentStatsService equipmentStatsService,
        IOptions<WorldConfiguration> worldConfiguration)
    {
        [UsedImplicitly]
        public async Task Handle(EntityDiedEvent evt)
        {
            if (evt.Killer is not PlayerComponentBundle killer || evt.Victim is not INonPlayableEntity) return;

            var recovery = equipmentStatsService.Resolve(killer).KillRecovery;
            if (recovery.IsEmpty) return;

            var changed = await killer.OnMapAsync(() =>
            {
                if (!killer.IsAlive) return Task.FromResult(false);

                killer.Hp = Math.Min(killer.MaxHp, killer.Hp + recovery.Hp);
                killer.Mp = Math.Min(killer.MaxMp, killer.Mp + recovery.Mp);
                killer.AddSpPoints(recovery.SpPoints, worldConfiguration);
                return Task.FromResult(true);
            });

            if (!changed) return;

            await killer.SendPacketAsync(killer.GenerateStat());
            if (recovery.SpPoints > 0)
            {
                await killer.SendPacketAsync(killer.GenerateSpPoint(worldConfiguration));
            }
        }
    }
}
