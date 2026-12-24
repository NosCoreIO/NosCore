//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NodaTime;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Infrastructure;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication;

public class HandledReportService(IDao<HandledReportDto, Guid> handledReportDao, IClock clock) : IHandledReportService, ISingletonService
{
    private static readonly Duration KeptFor = Duration.FromDays(30);
    private static readonly Duration ForgetEvery = Duration.FromDays(1);

    private Instant _forgetNextAt = Instant.MinValue;

    public async Task<bool> TryBeginAsync(Occurrence occurrence)
    {
        if (await handledReportDao.FirstOrDefaultAsync(s => s.ReportId == occurrence.Id) != null)
        {
            return false;
        }

        var now = clock.GetCurrentInstant();
        await handledReportDao.TryInsertOrUpdateAsync(new HandledReportDto { ReportId = occurrence.Id, HandledAt = now }).OrThrowAsync();
        if (now >= _forgetNextAt)
        {
            _forgetNextAt = now + ForgetEvery;
            await ForgetBeforeAsync(now - KeptFor);
        }

        return true;
    }

    private async Task ForgetBeforeAsync(Instant oldest)
    {
        var old = (await handledReportDao.Where(s => s.HandledAt < oldest).ToListAsync()).Select(s => s.ReportId).ToList();
        if (old.Count > 0)
        {
            await handledReportDao.TryDeleteAsync(old).OrThrowAsync();
        }
    }
}
