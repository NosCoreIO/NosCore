//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // Type 111: the character's cards that heal or bless the team when a monster falls or a NosMate is knocked out.
    [UsedImplicitly]
    public sealed class MateSynergyHandler(IBuffService buffService, ISessionRegistry sessionRegistry, IRandomProvider random)
    {
        [UsedImplicitly]
        public async Task Handle(EntityDiedEvent evt)
        {
            if (evt.Victim is MateComponentBundle fallen)
            {
                await MateDefeatedAsync(fallen);
            }
            else if (evt.Victim is INonPlayableEntity && evt.Killer is { } killer)
            {
                await MonsterDefeatedAsync(killer);
            }
        }

        private async Task MonsterDefeatedAsync(IAliveEntity killer)
        {
            PlayerComponentBundle? owner = killer switch
            {
                PlayerComponentBundle player => player,
                MateComponentBundle mate when sessionRegistry.TryGetCharacter(s => s.CharacterId == mate.OwnerId, out var found) => found,
                _ => null,
            };

            var killerCards = Cards(killer);
            foreach (var card in killerCards.Where(c => c.Effect() == BCardEffect.MateSynergyBuffOnSelfOnMonsterKillChance))
            {
                await buffService.InflictCardsAsync(killer, killer, [ChanceOf(card.FirstData, card.SecondData)]);
            }

            if (owner is not { } team)
            {
                return;
            }

            var percent = Cards(team).Where(c => c.Effect() == BCardEffect.MateSynergyMateHpRestoredOnMonsterKill).Sum(c => c.FirstData);
            if (killer is PlayerComponentBundle)
            {
                percent += killerCards.Where(c => c.Effect() == BCardEffect.MateSynergyAllMatesHpRestoredOnMonsterKillChance
                    && random.Next(0, 100) < c.FirstData).Sum(c => c.SecondData);
            }

            await HealMatesAsync(team, percent);
        }

        private async Task MateDefeatedAsync(MateComponentBundle fallen)
        {
            if (!sessionRegistry.TryGetCharacter(s => s.CharacterId == fallen.OwnerId, out var owner))
            {
                return;
            }

            var cards = Cards(owner);
            var ownerPercent = cards.Where(c => c.Effect() == BCardEffect.MateSynergyOwnerHpRestoredOnMateDefeat).Sum(c => c.FirstData);
            if (ownerPercent > 0)
            {
                var healed = await owner.OnMapAsync(() =>
                {
                    if (!owner.IsAlive || owner.Hp >= owner.MaxHp)
                    {
                        return Task.FromResult(false);
                    }

                    owner.Hp = Math.Min(owner.MaxHp, owner.Hp + owner.MaxHp * ownerPercent / 100);
                    return Task.FromResult(true);
                });
                if (healed)
                {
                    await owner.SendPacketAsync(owner.GenerateStat());
                }
            }

            var matePercent = cards.Where(c => c.Effect() == BCardEffect.MateSynergyMateHpRestoredOnMateDefeat).Sum(c => c.FirstData);
            await HealMatesAsync(owner, matePercent);
        }

        // The knocked-out mate has no HP left, so the filter below already leaves it out.
        private async Task HealMatesAsync(PlayerComponentBundle owner, int percent)
        {
            if (percent <= 0)
            {
                return;
            }

            var healed = await owner.OnMapAsync(() =>
            {
                var mates = new List<Services.MateService.Mate>();
                foreach (var mate in owner.Mates.Values.Where(m => m.IsTeamMember))
                {
                    if (mate.Entity is not { Hp: > 0 } entity || entity.Hp >= entity.MaxHp)
                    {
                        continue;
                    }

                    entity.Hp = Math.Min(entity.MaxHp, entity.Hp + entity.MaxHp * percent / 100);
                    mates.Add(mate);
                }

                return Task.FromResult(mates);
            });

            await owner.SendPacketsAsync(healed.Select(m => m.GeneratePst()));
        }

        private List<BCardDto> Cards(IAliveEntity entity) => buffService.GetActiveBuffs(entity).SelectMany(b => b.BCards).ToList();

        private static BCardDto ChanceOf(int chance, int cardId) => new()
        {
            Type = BCardEffect.BuffChanceCausing.Type(),
            SubType = BCardEffect.BuffChanceCausing.SubType(),
            FirstData = chance,
            SecondData = cardId,
        };
    }
}
