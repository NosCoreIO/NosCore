//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Autofac;
using Autofac.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.I18N;
using NosCore.Data.Enumerations.I18N;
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
            var builder = new ContainerBuilder();
            builder.Populate(services);
            using var autofac = builder.Build();
            using var microsoft = services.BuildServiceProvider();

            foreach (var provider in new IServiceProvider[] { microsoft, new AutofacServiceProvider(autofac) })
            {
                var localizer = provider.GetRequiredService<ILogLanguageLocalizer<LogLanguageKey>>();
                InLanguage("fr", () => Assert.AreEqual("Le compte 7 s'est connecté.", localizer[LogLanguageKey.ACCOUNT_ARRIVED, 7].Value));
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
