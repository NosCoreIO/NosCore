//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Hosting;
using NosCore.Shared.I18N;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace NosCore.WebApi.Tests.ApiTests
{
    [TestClass]
    public class RequestLimitTests
    {
        private readonly List<HttpResponseMessage> Responses = new();
        private WebApplication App;
        private HttpClient Client;

        [TestCleanup]
        public async Task CleanupAsync()
        {
            Responses.ForEach(response => response.Dispose());
            Client.Dispose();
            await App.DisposeAsync();
        }

        [TestMethod]
        public async Task RequestsWithinTheLimitAreAnswered()
        {
            await new Spec("Requests within the limit are answered")
                .GivenAsync(AnApiAllowing_RequestsAtOnce, 3)
                .WhenAsync(_RequestsAreMadeTo_, 3, "/sign-in")
                .Then(_ShouldBeAnsweredAnd_Refused, 3, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RequestsAboveTheLimitAreToldWhenToComeBack()
        {
            await new Spec("Requests above the limit are told when to come back")
                .GivenAsync(AnApiAllowing_RequestsAtOnce, 3)
                .WhenAsync(_RequestsAreMadeTo_, 5, "/sign-in")
                .Then(_ShouldBeAnsweredAnd_Refused, 3, 2)
                .And(TheRefusalsShouldSayWhenToRetry)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HealthChecksAreNeverRefused()
        {
            await new Spec("Health checks are never refused")
                .GivenAsync(AnApiAllowing_RequestsAtOnce, 3)
                .WhenAsync(_RequestsAreMadeTo_, 5, "/health/live")
                .Then(_ShouldBeAnsweredAnd_Refused, 5, 0)
                .ExecuteAsync();
        }

        private async Task AnApiAllowing_RequestsAtOnce(int burst)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RequestLimit:PerSecond"] = "1",
                ["RequestLimit:Burst"] = burst.ToString(),
            }).Build();
            var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
            builder.WebHost.UseKestrelCore().ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
            builder.Services.AddLogging();
            builder.Services.AddRouting();
            builder.Services.AddHealthChecks();
            builder.Services.AddI18NLogs();
            builder.Services.AddRequestLimit(configuration);
            App = builder.Build();
            App.UseRouting();
            App.UseRateLimiter();
            App.MapGet("/sign-in", () => Results.Ok());
            App.MapHealthEndpoints();
            await App.StartAsync();
            Client = new HttpClient { BaseAddress = new Uri(App.Urls.Single()) };
        }

        private async Task _RequestsAreMadeTo_(int count, string path)
        {
            for (var i = 0; i < count; i++)
            {
                Responses.Add(await Client.GetAsync(path));
            }
        }

        private void _ShouldBeAnsweredAnd_Refused(int answered, int refused)
        {
            Assert.AreEqual(answered, Responses.Count(r => r.StatusCode == HttpStatusCode.OK));
            Assert.AreEqual(refused, Responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
        }

        private void TheRefusalsShouldSayWhenToRetry() =>
            Assert.IsTrue(Responses.Where(r => r.StatusCode == HttpStatusCode.TooManyRequests)
                .All(r => r.Headers.RetryAfter?.Delta >= TimeSpan.FromSeconds(1)));
    }
}
