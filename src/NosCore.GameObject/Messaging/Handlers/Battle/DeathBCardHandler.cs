//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // A monster's cry (BCard 27/11) takes a share of its killer's HP. Whoever bears the special
    // immunity (BCard 25/41: Mandra Ear Defenders, Antler Hat, Donkey Hat) is spared. The data
    // gives that immunity no chance, so it always holds.
    [UsedImplicitly]
    public sealed class DeathBCardHandler(INpcCombatCatalog catalog, IBuffService buffService,
        IEquipmentStatsService equipmentStatsService, IPassiveSkillService passiveSkillService)
    {
        [UsedImplicitly]
        public async Task Handle(EntityDiedEvent evt)
        {
            if (evt.Killer is not PlayerComponentBundle killer) return;
            if (evt.Victim is not INonPlayableEntity victim || victim.NpcMonster == null) return;

            var bcards = catalog.GetDeathBCards(victim.NpcMonster.NpcMonsterVNum);
            if (bcards.Count == 0) return;

            var changed = await killer.OnMapAsync(() =>
            {
                var adjusted = false;
                foreach (var bcard in bcards)
                {
                    switch (bcard.Effect())
                    {
                        case BCardEffect.SpecialEffectsDecreaseKillerHp when !IsImmuneToTheCry(killer):
                            var damage = killer.MaxHp * bcard.FirstData / 100;
                            killer.Hp = Math.Max(1, killer.Hp - damage);
                            adjusted = true;
                            break;
                        case BCardEffect.SpecialEffectsIncreaseKillerHp:
                            var heal = killer.MaxHp * bcard.FirstData / 100;
                            killer.Hp = Math.Min(killer.MaxHp, killer.Hp + heal);
                            adjusted = true;
                            break;
                    }
                }

                return Task.FromResult(adjusted);
            });

            if (!changed) return;

            await killer.SendPacketAsync(killer.GenerateStat());
            if (killer.MapInstance != null)
            {
                await killer.MapInstance.SendPacketAsync(killer.GenerateStatInfo());
            }
        }

        private bool IsImmuneToTheCry(PlayerComponentBundle killer) =>
            buffService.GetActiveBuffs(killer).SelectMany(b => b.BCards)
                .Concat(equipmentStatsService.Resolve(killer).BCards ?? [])
                .Concat(passiveSkillService.GetBCards(killer))
                .Any(c => c.Effect() == BCardEffect.BuffEffectResistance);
    }
}
