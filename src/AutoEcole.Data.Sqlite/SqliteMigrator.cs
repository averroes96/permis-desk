using FluentMigrator.Runner;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AutoEcole.Data.Sqlite
{
    public sealed class SqliteMigrator
    {
        private readonly string _databaseFile;

        public SqliteMigrator(string databaseFile)
        {
            _databaseFile = databaseFile;
        }

        public void MigrateUp()
        {
            Run(runner => runner.MigrateUp());
        }

        public void MigrateUpTo(long version)
        {
            Run(runner => runner.MigrateUp(version));
        }

        private void Run(System.Action<IMigrationRunner> migrate)
        {
            var services = new ServiceCollection()
                .AddFluentMigratorCore()
                .ConfigureRunner(runner => runner
                    .AddSQLite()
                    .WithGlobalConnectionString(SqliteSession.ConnectionString(_databaseFile))
                    .ScanIn(typeof(SqliteMigrator).Assembly).For.Migrations())
                .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));

            using (var provider = services.BuildServiceProvider(false))
            using (var scope = provider.CreateScope())
            {
                migrate(scope.ServiceProvider.GetRequiredService<IMigrationRunner>());
            }
        }
    }
}
