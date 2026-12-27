//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MailService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterRankingService;

// The Messenger promises a reward to the first 3 in popularity, 100 in reputation and 10 in contribution. How many
// boxes each place gets is not known, so every place gets one.
public class RankingMonthCloseService(IDao<CharacterRankingDto, long> rankingDao, IRankedPlacesService rankedPlaces,
        IDao<IItemInstanceDto?, Guid> itemInstanceDao, IDao<MailDto, long> mailDao, IItemGenerationService itemProvider,
        IItemCatalog itemCatalog, IMailService mailService, IDaoTransactionScope daoTransactionScope, IClock clock)
    : IRankingMonthCloseService
{
    // Long enough for every channel to have saved the players who were online as the month turned.
    private static readonly Duration LateSavesWindow = Duration.FromMinutes(10);

    private static readonly Dictionary<CharacterRankingType, (short Places, short Box)> Prizes = new()
    {
        [CharacterRankingType.Popularity] = (3, 5993),
        [CharacterRankingType.Reputation] = (100, 5994),
        [CharacterRankingType.CombatPoints] = (10, 5995),
    };

    public async Task CloseIfDueAsync()
    {
        var now = clock.GetCurrentInstant();
        var month = RankingMonth.StartOf(now);
        if (now < month + LateSavesWindow || await rankingDao.Where(r => r.ClosesMonth && r.BuiltAt >= month).AnyAsync())
        {
            return;
        }

        // What was earned before the server kept last month's results is incomplete, so the first close pays nothing.
        var places = await rankingDao.Where(r => r.ClosesMonth).AnyAsync()
            ? await rankedPlaces.RankAsync(c => c.ComplimentsLastMonth(now), c => c.ReputationLastMonth(now), c => c.LastMonthPoints(now))
            : [];
        if (await StoreAsync(places, now) is not { } parcels)
        {
            return;
        }

        foreach (var parcel in parcels)
        {
            await mailService.ShowStoredMailAsync(parcel);
        }
    }

    // The places and their prizes are stored together, so a month is never paid twice or only in part.
    private async Task<List<long>?> StoreAsync(List<CharacterRankingPlaceDto> places, Instant now)
    {
        await using var transaction = daoTransactionScope.Begin();
        if (!await rankedPlaces.StoreAsync(new CharacterRankingDto { BuiltAt = now, ClosesMonth = true }, places, 0)
            || await PackPrizesAsync(places, now) is not { } parcels)
        {
            return null;
        }

        await transaction.CommitAsync();
        return parcels;
    }

    private async Task<List<long>?> PackPrizesAsync(IEnumerable<CharacterRankingPlaceDto> places, Instant now)
    {
        var parcels = new List<long>();
        foreach (var place in places)
        {
            var (paidPlaces, box) = Prizes[place.RankingType];
            if (place.Place > paidPlaces || itemCatalog.GetItem(box) == null)
            {
                continue;
            }

            if (await itemInstanceDao.TryInsertOrUpdateAsync(itemProvider.Create(box)) is not { } item
                || await mailDao.TryInsertOrUpdateAsync(new MailDto
                {
                    Date = now,
                    ReceiverId = place.CharacterId,
                    ItemInstanceId = item.Id,
                    Title = MailSenders.Game,
                    Message = string.Empty
                }) is not { } mail)
            {
                return null;
            }

            parcels.Add(mail.MailId);
        }

        return parcels;
    }
}
