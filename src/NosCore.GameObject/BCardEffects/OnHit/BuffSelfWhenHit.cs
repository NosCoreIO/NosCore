//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;

namespace NosCore.GameObject.BCardEffects.OnHit;

[HandlesBCard(BCardEffect.ChanceReceivingXBuffOnDefence)]
[HandlesBCard(BCardEffect.AddBuffOnReceiveAttack)]
[HandlesBCard(BCardEffect.CleansingArmourPowerChance)]
[HandlesBCard(BCardEffect.RegenerationPowerChance)]
[HandlesBCard(BCardEffect.FlamePowerChance)]
[HandlesBCard(BCardEffect.PurityPowerChance)]
[HandlesBCard(BCardEffect.ResistancePowerChance)]
[HandlesBCard(BCardEffect.BloodPowerChance)]
[HandlesBCard(BCardEffect.ConversionPowerChance)]
[HandlesBCard(BCardEffect.UnyieldingPowerChance)]
[HandlesBCard(BCardEffect.InstinctPowerChance)]
[HandlesBCard(BCardEffect.HealingPowerChance)]
public sealed class BuffSelfWhenHit : IBCardOnHitEffect
{
    public static OnHitTrigger Trigger => OnHitTrigger.SelfWhenHit;
}
