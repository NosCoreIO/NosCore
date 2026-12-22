//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NosCore.GameObject.Ecs;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Core.Concurrency;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.GroupService;

public sealed class CoupleBuffService(IFriendHub friendHub, IBuffService buffService, ICardCatalog cardCatalog)
    : ICoupleBuffService, ISingletonService
{
    // A refresh that read the group before a leave must not apply the buff after the leave's own refresh.
    // The spouse is looked up before the lock: that asks the master, which gives the map back, and
    // map work may be waiting on this lock.
    private readonly AsyncLock _lock = new();

    public async Task RefreshAsync(IEnumerable<PlayerComponentBundle> characters)
    {
        if (cardCatalog.GetTriggeredCard(CardTrigger.SpouseInGroup) is not { } card)
        {
            return;
        }

        var refreshed = new HashSet<long>();
        foreach (var character in characters)
        {
            // A member leaving the world while the group changes has no entity left to refresh.
            try
            {
                if (refreshed.Add(character.VisualId))
                {
                    await RefreshAsync(character, card);
                }
            }
            catch (InvalidOperationException) when (character.HasLeft)
            {
            }
        }
    }

    private async Task RefreshAsync(PlayerComponentBundle character, CardDto card)
    {
        var spouses = (await friendHub.GetFriendsAsync(character.VisualId))
            .Where(s => s.RelationType == CharacterRelationType.Spouse)
            .Select(s => s.CharacterId)
            .ToList();
        using var _ = await _lock.AcquireAsync();
        var withSpouse = character.Group is { Count: > 1 } group && spouses.Any(group.IsMember);
        var hasBuff = buffService.HasBuff(character, card.CardId);
        if (withSpouse && !hasBuff)
        {
            await buffService.ApplyPermanentAsync(character, card, cardCatalog.GetCardBCards(card.CardId));
        }
        else if (!withSpouse && hasBuff)
        {
            await buffService.RemoveAsync(character, card.CardId);
        }
    }
}
