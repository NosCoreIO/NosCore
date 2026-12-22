//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Ecs;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Algorithm.HpService;
using NosCore.Algorithm.MpService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.Networking;

namespace NosCore.GameObject.Services.BattleService;

public sealed class VitalityService(
    IHpService hpService,
    IMpService mpService,
    EquipmentService.IEquipmentStatsService equipmentStatsService,
    IBuffService buffService,
    SkillService.IPassiveSkillService passiveSkillService) : IVitalityService, ISingletonService
{
    public bool Refresh(PlayerComponentBundle character)
    {
        var gear = equipmentStatsService.Resolve(character);
        var cards = gear.BCards.Concat(buffService.GetActiveBuffs(character).SelectMany(b => b.BCards))
            .Concat(passiveSkillService.GetBCards(character));

        var baseHp = (int)hpService.GetHp(character.Class, character.Level);
        var baseMp = (int)mpService.GetMp(character.Class, character.Level);
        var hp = baseHp + gear.Hp;
        var mp = baseMp + gear.Mp;

        var totals = new VitalityTotals { HpPercent = gear.SpecialistHpMpPercent, MpPercent = gear.SpecialistHpMpPercent };
        foreach (var card in cards)
        {
            BCardEffectDispatch.ApplyVitality(new BCardLineContext<VitalityTotals>(totals, card, character.Level));
        }

        hp += totals.Hp;
        mp += totals.Mp;
        hp += hp * totals.HpPercent / 100;
        mp += mp * totals.MpPercent / 100;

        hp += BoostedAddition(hp - baseHp, hp, totals.AdditionalHpPercent, totals.AdditionalHpCap);
        mp += BoostedAddition(mp - baseMp, mp, totals.AdditionalMpPercent, totals.AdditionalMpCap);

        hp = Math.Max(1, hp);
        mp = Math.Max(1, mp);

        if (character.MaxHp == hp && character.MaxMp == mp)
        {
            return false;
        }

        character.MaxHp = hp;
        character.MaxMp = mp;

        character.Hp = Math.Min(character.Hp, hp);
        character.Mp = Math.Min(character.Mp, mp);
        return true;
    }

    public async Task RefreshAndNotifyAsync(PlayerComponentBundle character)
    {
        if (!Refresh(character))
        {
            return;
        }

        if (character is Ecs.PlayerComponentBundle player)
        {
            await player.SendPacketAsync(player.GenerateStat());
        }
    }

    public static int BoostedAddition(int additional, int maximum, int percent, int capPercent)
    {
        if (percent <= 0 || additional <= 0)
        {
            return 0;
        }

        var boost = additional * percent / 100;
        if (capPercent <= 0)
        {
            return boost;
        }

        // Already at or over the ceiling: the effect adds nothing rather than taking away.
        var ceiling = maximum * capPercent / 100;
        return Math.Min(boost, Math.Max(0, ceiling - additional));
    }
}
