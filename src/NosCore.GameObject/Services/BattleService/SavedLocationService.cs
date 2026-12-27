//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Map;

namespace NosCore.GameObject.Services.BattleService;

// Type 83 subtype 5, "Teleports you and %s group members to the saved location": the first cast stores the
// caster's cell under the card the skill puts on the caster; a cast while that card lasts takes the caster,
// the group members around and their NosMates back to the cell and uses the card up.
public interface ISavedLocationService
{
    bool IsReturn(IAliveEntity caster, SkillInfo skill);

    SkillInfo PrepareReturn(SkillInfo skill);

    Task FinishAsync(IAliveEntity caster, MapInstance mapInstance, SkillInfo skill, bool isReturn);
}

public sealed class SavedLocationService(IBuffService buffService,
    MateService.IPartnerSkillCatalog partnerSkillCatalog) : ISavedLocationService, ISingletonService
{
    // Packet traces of a cast that stores the cell and of the cast that returns to it give these effects and the
    // returning cast's 60 s reuse time; neither is in the skill or card data.
    private const ushort MarkEffect = 4497;
    private const ushort ReturnEffect = 4483;
    private const int ArrivalEffect = 4482;
    private const short ReturnCooldown = 600;

    public bool IsReturn(IAliveEntity caster, SkillInfo skill) =>
        caster is PlayerComponentBundle { HasTeleportMark: true } player
        && Applies(skill)
        && MarkCard(skill) is { } card
        && buffService.HasBuff(player, card);

    // The returning cast does not store the cell again, so it leaves the card off the caster.
    public SkillInfo PrepareReturn(SkillInfo skill) => skill with
    {
        Cooldown = ReturnCooldown,
        BCards = skill.BCards.Where(card => !IsMarkCard(card)).ToList(),
    };

    public async Task FinishAsync(IAliveEntity caster, MapInstance mapInstance, SkillInfo skill, bool isReturn)
    {
        if (caster is not PlayerComponentBundle player || !Applies(skill))
        {
            return;
        }

        if (isReturn)
        {
            await ReturnAsync(player, mapInstance, skill);
            return;
        }

        if (player.HasTeleportMark)
        {
            await mapInstance.SendPacketAsync(Mark(player, MarkEffect, player.TeleportMarkX, player.TeleportMarkY, true));
        }

        player.TeleportMarkX = player.PositionX;
        player.TeleportMarkY = player.PositionY;
        player.HasTeleportMark = true;
        await mapInstance.SendPacketAsync(Mark(player, MarkEffect, player.PositionX, player.PositionY, false));
    }

    private async Task ReturnAsync(PlayerComponentBundle player, MapInstance mapInstance, SkillInfo skill)
    {
        var x = player.TeleportMarkX;
        var y = player.TeleportMarkY;
        await mapInstance.SendPacketAsync(Mark(player, ReturnEffect, x, y, false));

        var travellers = player.PartyOn(mapInstance.EcsWorld)
            .Where(member => member.VisualId == player.VisualId
                || member.IsAlive && Math.Abs(member.PositionX - player.PositionX) <= skill.TargetRange
                && Math.Abs(member.PositionY - player.PositionY) <= skill.TargetRange)
            .ToList();
        await travellers.ForEachPlayerAsync(async member =>
        {
            foreach (var mate in member.Mates.Values)
            {
                if (mate.Entity is not { IsAlive: true } entity || !ReferenceEquals(entity.MapInstance, mapInstance))
                {
                    continue;
                }

                await mapInstance.SendPacketAsync(entity.GenerateOut());
                entity.PositionX = x;
                entity.PositionY = y;
                await mapInstance.SendPacketAsync(entity.GenerateIn(
                    mate.SpecialistSkills(member.Inventory, partnerSkillCatalog)));
                await mapInstance.SendPacketAsync(entity.GenerateEff(ArrivalEffect));
            }
        });

        await travellers.Where(member => member.VisualId != player.VisualId)
            .ForEachPlayerAsync(member => member.TeleportAsync(x, y));

        await player.TeleportAsync(x, y);
        await mapInstance.SendPacketAsync(Mark(player, MarkEffect, x, y, true));
        player.HasTeleportMark = false;
        if (MarkCard(skill) is { } card)
        {
            await buffService.RemoveAsync(player, card);
        }
    }

    private static bool Applies(SkillInfo skill) =>
        skill.BCards.Any(card => card.Effect() == BCardEffect.MeteoriteTeleportTeleportYouAndGroupToSavedLocation);

    private static bool IsMarkCard(BCardDto card) => card.Effect() == BCardEffect.BuffChanceCausing && card.AppliesToCaster;

    private static short? MarkCard(SkillInfo skill) => skill.BCards
        .Where(IsMarkCard)
        .Select(card => (short?)card.SecondData)
        .FirstOrDefault();

    // The mark is drawn under the caster's id, so the client can clear it from the same key.
    private static GroundEffectPacket Mark(PlayerComponentBundle player, ushort effect, short x, short y, bool isRemoval) => new()
    {
        Effect = effect,
        XYCoordinates = player.VisualId.ToString(System.Globalization.CultureInfo.InvariantCulture),
        MapX = (ushort)x,
        MapY = (ushort)y,
        IsRemoval = isRemoval,
    };
}
