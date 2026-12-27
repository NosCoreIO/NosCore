//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Hosting;
using NosCore.Core.I18N;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Resource;
using NosCore.Shared.Configuration;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Globalization;
using System.Linq;

namespace NosCore.Core.Tests
{
    [TestClass]
    public class TranslationLocalizerTests
    {
        private readonly TranslationLocalizer _localizer = new();

        [TestMethod]
        [DoNotParallelize]
        public void TheServerUsesItsConfiguredLanguageForFormattingAndTranslations()
        {
            var ui = CultureInfo.DefaultThreadCurrentUICulture;
            var current = CultureInfo.DefaultThreadCurrentCulture;
            try
            {
                CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("pl");
                new LanguageConfiguration { Language = RegionType.FR }.ApplyHostLanguage();

                Assert.AreEqual("fr", CultureInfo.DefaultThreadCurrentCulture?.Name);
                Assert.AreEqual("fr", CultureInfo.DefaultThreadCurrentUICulture?.Name);
            }
            finally
            {
                CultureInfo.DefaultThreadCurrentUICulture = ui;
                CultureInfo.DefaultThreadCurrentCulture = current;
            }
        }

        [TestMethod]
        public void ATranslatedKeyIsReadInTheThreadsLanguage() =>
            InLanguage("fr", () => Assert.AreEqual("Le compte 7 s'est connecté.",
                _localizer[nameof(LogLanguageKey.ACCOUNT_ARRIVED), 7].Value));

        [TestMethod]
        public void AKeyTheLanguageLacksFallsBackToEnglish() =>
            InLanguage("fr", () =>
            {
                var text = _localizer[nameof(LogLanguageKey.LANGUAGE_MISSING)];
                Assert.IsFalse(text.ResourceNotFound);
                Assert.AreEqual("{File} is missing: its texts are left untranslated in that language", text.Value);
            });

        [TestMethod]
        public void AnUnknownKeyIsReportedAsNotFound() =>
            InLanguage("en", () => Assert.IsTrue(_localizer["NOT_A_KEY"].ResourceNotFound));

        [TestMethod]
        public void OnlyEnglishListsTheFallbackTexts() =>
            InLanguage("fr", () =>
            {
                var own = _localizer.GetAllStrings(false).Select(text => text.Name).ToList();
                Assert.IsFalse(own.Contains(nameof(LogLanguageKey.LANGUAGE_MISSING)));
                Assert.IsTrue(_localizer.GetAllStrings(true).Any(text => text.Name == nameof(LogLanguageKey.LANGUAGE_MISSING)));
            });

        [TestMethod]
        public void EveryContainerReadsTheGeneratedTranslations()
        {
            var services = new ServiceCollection().AddLogging().AddI18NLogs().AddTranslations();
            services.AddTransient<ILogLanguageLocalizer<LanguageKey>, LogLanguageLocalizer<LanguageKey, LocalizedResources>>();
            services.AddTransient<IGameLanguageLocalizer, GameLanguageLocalizer>();
            var builder = new ContainerBuilder();
            builder.Populate(services);
            using var autofac = builder.Build();
            using var microsoft = services.BuildServiceProvider();

            foreach (var provider in new IServiceProvider[] { microsoft, new AutofacServiceProvider(autofac) })
            {
                var localizer = provider.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>();
                var player = provider.GetRequiredService<IGameLanguageLocalizer>();
                InLanguage("fr", () =>
                {
                    Assert.AreEqual("Channel", player[LanguageKey.CHANNEL, RegionType.EN].Value);
                    Assert.AreEqual("Le compte 7 s'est connecté.", localizer[LogLanguageKey.ACCOUNT_ARRIVED, 7].Value);
                });
            }
        }

        private static void InLanguage(string language, Action check)
        {
            var ui = CultureInfo.CurrentUICulture;
            var current = CultureInfo.CurrentCulture;
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new CultureInfo(language);
            try
            {
                check();
            }
            finally
            {
                CultureInfo.CurrentUICulture = ui;
                CultureInfo.CurrentCulture = current;
            }
        }
    }
}
