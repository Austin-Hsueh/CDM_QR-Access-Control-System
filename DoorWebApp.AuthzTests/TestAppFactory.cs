using DoorDB;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Migrations;

namespace DoorWebApp.AuthzTests
{
    /// <summary>
    /// 行程內測試 host（framework test client，不經真 socket）。
    /// DB 換 SQLite in-memory；移除 Quartz 排程（啟動即跑的工作會連門禁設備／DB）；連線字串覆蓋為黑洞值。
    /// </summary>
    public class TestAppFactory : WebApplicationFactory<Program>
    {
        static TestAppFactory()
        {
            Set("ASPNETCORE_ENVIRONMENT", "Testing");
            Set("ConnectionStrings__DoorDB", "Server=127.0.0.1;Port=1;Database=x;User=x;Password=x");
            Set("ConnectionStrings__ERPDB", "Server=127.0.0.1;Port=1;Database=x;User=x;Password=x");
            Set("JwtSettings__Issuer", "authz-test");
            Set("JwtSettings__SignKey", "authz-test-signing-key-0123456789abcdef");
        }

        private static void Set(string k, string v) => Environment.SetEnvironmentVariable(k, v);

        private readonly SqliteConnection connection = new("DataSource=:memory:");

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) connection.Dispose();
        }

        private sealed class NoopMigrator : IMigrator
        {
            public void Migrate(string targetMigration = null) { }
            public Task MigrateAsync(string targetMigration = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
            public string GenerateScript(string fromMigration = null, string toMigration = null, MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default) => "";
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                foreach (var d in services.Where(s => s.ServiceType == typeof(IHostedService)
                             && (s.ImplementationType?.FullName ?? "").Contains("Quartz")).ToList())
                    services.Remove(d);

                foreach (var t in new[] { typeof(DbContextOptions<DoorDbContext>), typeof(DoorDbContext) })
                    foreach (var d in services.Where(s => s.ServiceType == t).ToList())
                        services.Remove(d);

                // Program.Main 會呼叫 Database.Migrate()（需關聯式 provider）；遷移含 MySQL 專用 SQL，
                // 故用 SQLite in-memory＋no-op IMigrator，由 EnsureCreated 依模型建表。
                connection.Open();
                services.AddDbContext<DoorDbContext>(o => o.UseSqlite(connection).ReplaceService<IMigrator, NoopMigrator>());
            });
        }
    }
}
