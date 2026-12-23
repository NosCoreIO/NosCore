//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// The HP and MP a bearer's cards move on one pulse. Percents of the maximum and fixed amounts add up;
// shares of what is missing or left compound over the intervals due. HP lost to side effects that fire
// once stays out of the 61/21 and 61/22 scaling.
public sealed class PulseVitals
{
    private long _hpGainPercent, _hpLossPercent, _mpGainPercent, _mpLossPercent;
    private long _hpGainFixed, _hpLossFixed, _mpGainFixed, _mpLossFixed;
    private long _oneOffHpLossPercent, _oneOffHpLossFixed;
    private double _hpLostKept = 1, _hpLeftKept = 1, _mpLostKept = 1, _mpLeftKept = 1, _oneOffHpLeftKept = 1;

    public bool IsEmpty => _hpGainPercent == 0 && _hpLossPercent == 0 && _mpGainPercent == 0 && _mpLossPercent == 0
        && _hpGainFixed == 0 && _hpLossFixed == 0 && _mpGainFixed == 0 && _mpLossFixed == 0
        && _hpLostKept == 1 && _hpLeftKept == 1 && _oneOffHpLeftKept == 1 && _mpLostKept == 1 && _mpLeftKept == 1;

    // A fixed amount that scales with a level scales with the level of whoever applied the card.
    public void Add(VitalEffect vital, BCardDto bCard, long times, IAliveEntity target, BuffInstance buff, bool oneOff)
    {
        if (vital.Basis is VitalBasis.Missing or VitalBasis.Remaining)
        {
            var kept = Kept(BattleStatsProvider.ScaleByLevel(bCard, target.Level), times);
            switch (vital.Bar, vital.Basis)
            {
                case (VitalBar.Hp, VitalBasis.Missing): _hpLostKept *= kept; break;
                case (VitalBar.Mp, VitalBasis.Missing): _mpLostKept *= kept; break;
                case (VitalBar.Hp, _) when oneOff: _oneOffHpLeftKept *= kept; break;
                case (VitalBar.Hp, _): _hpLeftKept *= kept; break;
                default: _mpLeftKept *= kept; break;
            }

            return;
        }

        var percent = vital.Basis == VitalBasis.Maximum;
        var amount = times * BattleStatsProvider.ScaleByLevel(bCard, percent ? target.Level : buff.CasterLevel ?? target.Level);
        switch (vital.Bar, vital.Gain, percent)
        {
            case (VitalBar.Hp, true, true): _hpGainPercent += amount; break;
            case (VitalBar.Hp, false, true):
                _hpLossPercent += amount;
                _oneOffHpLossPercent += oneOff ? amount : 0;
                break;
            case (VitalBar.Mp, true, true): _mpGainPercent += amount; break;
            case (VitalBar.Mp, false, true): _mpLossPercent += amount; break;
            case (VitalBar.Hp, true, false): _hpGainFixed += amount; break;
            case (VitalBar.Hp, false, false):
                _hpLossFixed += amount;
                _oneOffHpLossFixed += oneOff ? amount : 0;
                break;
            case (VitalBar.Mp, true, false): _mpGainFixed += amount; break;
            default: _mpLossFixed += amount; break;
        }
    }

    public void Add(PulseTotals pulse)
    {
        _hpGainPercent += pulse.HpGainPercent;
        _hpGainFixed += pulse.HpGainFixed;
        _hpLossFixed += pulse.HpLossFixed;
        _mpGainFixed += pulse.MpGainFixed;
    }

    public long HpGain(IAliveEntity target) =>
        target.MaxHp * _hpGainPercent / 100 + _hpGainFixed + (long)Math.Round((target.MaxHp - target.Hp) * (1 - _hpLostKept));

    // The bearer's debuff count scales the HP lost over time, but not what a side effect takes once.
    public long HpLoss(IAliveEntity target, long debuffDamagePercent)
    {
        var oneOff = target.MaxHp * _oneOffHpLossPercent / 100 + _oneOffHpLossFixed
            + (long)Math.Round(target.Hp * _hpLeftKept * (1 - _oneOffHpLeftKept));
        var overTime = target.MaxHp * _hpLossPercent / 100 + _hpLossFixed + (long)Math.Round(target.Hp * (1 - _hpLeftKept))
            - target.MaxHp * _oneOffHpLossPercent / 100 - _oneOffHpLossFixed;
        return Math.Max(0, overTime * (100 + debuffDamagePercent) / 100) + oneOff;
    }

    public long MpGain(IAliveEntity target) =>
        target.MaxMp * _mpGainPercent / 100 + _mpGainFixed + (long)Math.Round((target.MaxMp - target.Mp) * (1 - _mpLostKept));

    public long MpLoss(IAliveEntity target) =>
        target.MaxMp * _mpLossPercent / 100 + _mpLossFixed + (long)Math.Round(target.Mp * (1 - _mpLeftKept));

    private static double Kept(long percent, long times) =>
        Math.Pow(1 - Math.Clamp(percent, 0, 100) / 100.0, times);
}
