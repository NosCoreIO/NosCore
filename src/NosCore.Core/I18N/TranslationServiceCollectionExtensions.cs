//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using NosCore.Data.Resource;

namespace NosCore.Core.I18N
{
    public static class TranslationServiceCollectionExtensions
    {
        // AddI18NLogs binds IStringLocalizer<> to resx lookups; this closed registration takes precedence for our texts.
        public static IServiceCollection AddTranslations(this IServiceCollection services) =>
            services.AddSingleton<IStringLocalizer<LocalizedResources>, TranslationLocalizer>();
    }
}
