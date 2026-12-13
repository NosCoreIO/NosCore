//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Core.Concurrency;
using NosCore.Data.Enumerations.Buff;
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
    private readonly AsyncLock _lock = new();

    public async Task RefreshAsync(IEnumerable<PlayerComponentBundle> characters)
    {
        using var _ = await _lock.AcquireAsync();
        if (cardCatalog.GetTriggeredCard(CardTrigger.SpouseInGroup) is not { } card)
        {
            return;
        }

        foreach (var character in characters.DistinctBy(s => s.VisualId))
        {
            var spouses = (await friendHub.GetFriendsAsync(character.VisualId))
                .Where(s => s.RelationType == CharacterRelationType.Spouse)
                .Select(s => s.CharacterId);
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
}
