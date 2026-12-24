//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Dao;
using NosCore.Data.Dto;
using NosCore.Database.Entities;
using NosCore.Database.Mapping;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.Tests.Shared;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.InterChannelCommunication;

[TestClass]
public class HandledReportServiceTests
{
    private TestWorld World;
    private HandledReportService _service;

    [TestInitialize]
    public async Task SetupAsync()
    {
        World = await TestWorld.CreateAsync();
        _service = new HandledReportService(new Dao<HandledReport, HandledReportDto, Guid>(
            NullLogger<Dao<HandledReport, HandledReportDto, Guid>>.Instance, TestLocalizers.DaoLog, World.DbContextBuilder, EntityMapper.Instance), World.Clock);
    }

    [TestMethod]
    public async Task AReportIsNewOnlyOnce()
    {
        var occurrence = Occurrence.Now(World.Clock);

        Assert.IsTrue(await _service.TryBeginAsync(occurrence));
        Assert.IsFalse(await _service.TryBeginAsync(occurrence));
        Assert.IsTrue(await _service.TryBeginAsync(Occurrence.Now(World.Clock)));
    }

    [TestMethod]
    public async Task AReportIsForgottenAfterAMonth()
    {
        var old = Occurrence.Now(World.Clock);
        var recent = Occurrence.Now(World.Clock);
        await _service.TryBeginAsync(old);
        World.Clock.Advance(Duration.FromDays(20));
        await _service.TryBeginAsync(recent);
        World.Clock.Advance(Duration.FromDays(11));

        await _service.TryBeginAsync(Occurrence.Now(World.Clock));

        Assert.IsFalse(await _service.TryBeginAsync(recent));
        Assert.IsTrue(await _service.TryBeginAsync(old));
    }
}
