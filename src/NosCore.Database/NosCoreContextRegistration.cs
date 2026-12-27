//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace NosCore.Database
{
    public static class NosCoreContextRegistration
    {
        public static DbContextOptionsBuilder UseNosCoreDatabase(this DbContextOptionsBuilder builder, string connectionString) =>
            builder.UseNpgsql(connectionString, options => options.UseNodaTime())
                .ReplaceService<IMigrationsSqlGenerator, EnumLabelMigrationsSqlGenerator>();

        public static IServiceCollection AddNosCoreContext(this IServiceCollection services, string connectionString, IModel? model = null) =>
            services.AddDbContext<NosCoreContext>((provider, builder) =>
            {
                builder.UseNosCoreDatabase(connectionString).AddInterceptors(provider.GetServices<IInterceptor>());
                if (model != null)
                {
                    builder.UseModel(model);
                }
            });
    }
}
