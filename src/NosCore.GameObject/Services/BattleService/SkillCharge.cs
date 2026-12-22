//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.ArenaService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MovementService;
using NosCore.Networking;
using NosCore.Shared.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.Core.Observability;

namespace NosCore.GameObject.Services.BattleService;

// A charge skill stores a bonus that the next attack carries.
public static class SkillCharge
{
    // Every blow of the next attack carries the charge, whether it lands or not.
    public static async Task<SkillInfo> SpendAsync(IAliveEntity origin, SkillInfo skill)
    {
        if (skill.Kind == SkillKind.Debuff || origin is not PlayerComponentBundle { ChargeBCards: { } charge } player)
        {
            return skill;
        }

        player.ChargeBCards = null;
        await SendAsync(player, 0);
        return skill with { ChargeBCards = charge };
    }

    // A trace shows a level 92 character holding a charge of 2724, far above any charge skill's
    // own bonus, so the live value may be worked out some other way.
    public static int Value(IReadOnlyList<BCardDto> cards, int level) => cards
        .Where(card => card.Type == BCardType.CardType.AttackPower)
        .Sum(card => BattleStatsProvider.ScaleByLevel(card, level));

    // A charge is drawn as card 0, its value given both as the charge and as the duration.
    public static Task SendAsync(PlayerComponentBundle player, int value) =>
        player.MapInstance?.SendPacketAsync(new BfPacket
        {
            VisualType = player.VisualType,
            VisualId = player.VisualId,
            Buff = new BfPacket.BuffElementSubPacket { ChargeValue = value, BuffId = 0, Duration = value },
            BuffLevel = player.Level,
        }) ?? Task.CompletedTask;
}
