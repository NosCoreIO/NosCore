//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;

namespace NosCore.GameObject.Ecs.Extensions;

public static class BuffDisplayExtensions
{
    private const byte CardArgument = 3;

    public static async Task ShowVitalsAsync(this IAliveEntity entity, int hpChange)
    {
        await entity.ShowOwnBarsAsync();
        if (entity.MapInstance != null)
        {
            await entity.ShowHpChangeAsync(hpChange);
            await entity.MapInstance.SendPacketAsync(entity.GenerateStatInfo());
        }
    }

    // A player reads their HP and MP off `stat`, and those of their NosMates off `pst`.
    public static Task ShowOwnBarsAsync(this IAliveEntity entity) => entity switch
    {
        PlayerComponentBundle player => player.SendPacketAsync(player.GenerateStat()),
        MateComponentBundle mate when mate.OwnerOnMap() is { } owner => owner.SendPacketAsync(mate.Mate.GeneratePst()),
        _ => Task.CompletedTask,
    };

    // The number floats over the target for everyone on the map; MP has no such number.
    public static Task ShowHpChangeAsync(this IAliveEntity target, int hpChange)
    {
        if (hpChange == 0 || target.MapInstance is not { } map)
        {
            return Task.CompletedTask;
        }

        return hpChange > 0
            ? map.SendPacketAsync(target.GenerateRc(hpChange))
            : map.SendPacketAsync(new DmPacket
            {
                VisualType = target.VisualType,
                VisualId = target.VisualId,
                Damages = -hpChange,
                DamageType = DamagePacketType.Damage
            });
    }

    // Only the bearer reads which card started or ended, and only for a card with a bf icon.
    public static Task AnnounceBuffAsync(this IAliveEntity target, BuffInstance buff, Game18NConstString message,
        SayColorType color = SayColorType.WhiteTimeout) =>
        target is PlayerComponentBundle player && !buff.Static
            ? player.SendPacketAsync(player.GenerateSayi(color, message, CardArgument, buff.CardId.ToString()))
            : Task.CompletedTask;

    // The client takes a bf with no duration as the end of the card, so one without an end has its icon in vb.
    public static Task ShowPermanentIconAsync(this IAliveEntity target, short cardId, bool shown) =>
        target is PlayerComponentBundle player
            ? player.SendPacketAsync(new VbPacket { CardId = cardId, IsActivated = shown, RemainingTime = shown ? null : 0 })
            : Task.CompletedTask;

    public static async Task TakeDownBuffIconAsync(this IAliveEntity target, BuffInstance buff)
    {
        if (buff.Static || buff.IsPermanent)
        {
            await target.ShowPermanentIconAsync(buff.CardId, false);
        }

        if (buff.Static)
        {
            return;
        }

        if (target.MapInstance == null)
        {
            return;
        }

        await target.MapInstance.SendPacketAsync(new BfPacket
        {
            VisualType = target.VisualType,
            VisualId = target.VisualId,
            Buff = new BfPacket.BuffElementSubPacket
            {
                ChargeValue = 0,
                BuffId = buff.CardId,
                Duration = 0,
            },
            // A player's card comes down at the bearer's own level, whoever cast it.
            BuffLevel = target is PlayerComponentBundle ? target.Level : buff.CasterLevel ?? 0,
        });
        if (buff.HasLastingEffect)
        {
            await target.MapInstance.SendPacketAsync(target.GenerateBfe(buff.CardId, Duration.Zero));
        }
    }
}
