//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;

namespace NosCore.GameObject.Services.BattleService;

public sealed class DamageTransferService(IBuffService buffService, IMagicArmourService magicArmourService,
    IManaShieldService manaShieldService, IRegenerationService regenerationService, ISessionRegistry sessionRegistry,
    IRandomProvider random) : IDamageTransferService
{
    private const int NoCell = -1;
    private const int ProtectorHitEffect = 1047;
    private static readonly int[] ProtectedEffects = [4345, 4347];

    public async Task<int> TransferAsync(IAliveEntity attacker, IAliveEntity target, int damage)
    {
        if (damage <= 0 || target.MapInstance is not { } map)
        {
            return 0;
        }

        var (protector, percent) = buffService.GetActiveBuffs(target)
            // A caster that has left the map has no state left to read, so its presence is checked first.
            .Where(buff => buff.Caster is { } caster && BuffVitals.IsOn(caster, map) && caster.IsAlive
                && (caster.VisualType, caster.VisualId) != (target.VisualType, target.VisualId)
                && !buffService.HasEffect(caster, BCardEffect.NoDefeatAndNoDamageNeverReceiveDamage))
            .Select(buff => (buff.Caster, Percent: buff.BCards
                .Where(c => c.Effect() == BCardEffect.DamageConvertingSkillTransferInflictedDamage)
                .Sum(c => c.FirstData)))
            .FirstOrDefault(share => share.Percent > 0);
        if (protector == null)
        {
            return 0;
        }

        var share = (int)((long)damage * Math.Min(percent, 100) / 100);
        if (share <= 0)
        {
            return 0;
        }

        await HurtAsync(protector, share);
        await map.SendPacketAsync(new SuPacket
        {
            VisualType = attacker.VisualType,
            VisualId = attacker.VisualId,
            TargetVisualType = protector.VisualType,
            TargetId = protector.VisualId,
            SkillVnum = null,
            AttackAnimation = null,
            SkillEffect = ProtectorHitEffect,
            PositionX = NoCell,
            PositionY = NoCell,
            TargetIsAlive = protector.IsAlive,
            HpPercentage = protector.MaxHp > 0 ? (byte)(protector.Hp * 100L / protector.MaxHp) : (byte)0,
            Damage = (uint)share,
            HitMode = SuPacketHitMode.SuccessAttack,
            SkillTypeMinusOne = 1,
        });
        await map.SendPacketAsync(target.GenerateEff(ProtectedEffects[random.Next(0, ProtectedEffects.Length)]));
        return share;
    }

    // Shields take the share as they take a blow, defence and dodge do not. The protector is left standing.
    private async Task HurtAsync(IAliveEntity protector, int share)
    {
        if (!buffService.KeepsHp(protector))
        {
            var loss = await manaShieldService.AbsorbAsync(protector, await magicArmourService.AbsorbAsync(protector, share));
            var hp = Math.Max(1, protector.Hp - loss);
            var hurt = hp < protector.Hp;
            protector.Hp = hp;
            if (hurt)
            {
                await buffService.RemoveEffectAsync(protector, BCardEffect.SeSpecialistEndsOnDamageTaken);
            }
        }

        if (protector is PlayerComponentBundle player)
        {
            regenerationService.NotifyDamaged(player);
        }

        await HitPackets.SendTargetStatAsync(protector, sessionRegistry);
    }
}
