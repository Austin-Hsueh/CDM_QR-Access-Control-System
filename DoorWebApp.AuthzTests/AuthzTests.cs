using System.Net;
using System.Text;
using DoorDB;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;
using Xunit.Abstractions;

namespace DoorWebApp.AuthzTests
{
    /// <summary>
    /// 全路由授權結構測試（authz 審查 2026-11-25）。
    /// 列舉所有 controller 端點，不帶憑證各打一次，必須回 401/403/404。
    /// 刻意公開放 PublicWhitelist；審查確認匿名可達的漏洞放 KnownUnprotected（另有 skip 測試追蹤）。
    /// WebApplicationFactory 為行程內 test client，不經真 socket／反向代理。
    /// </summary>
    public class AuthzTests : IClassFixture<TestAppFactory>
    {
        private const string KnownVuln = "已知漏洞，見 authz 審查 2026-11-25";
        private readonly TestAppFactory factory;
        private readonly ITestOutputHelper output;

        public AuthzTests(TestAppFactory factory, ITestOutputHelper output)
        {
            this.factory = factory;
            this.output = output;
        }

        // 刻意公開：登入、忘記密碼（機制本身另列發現）
        public static readonly HashSet<string> PublicWhitelist = new()
        {
            "POST api/v1/User/login",
            "POST api/v1/User/resetPassword",
        };

        // 審查確認匿名可達的端點；修好一支就移除
        public static readonly HashSet<string> KnownUnprotected = new()
        {
            "GET api/pdf/v1/CompanyProfitSummary",
            "GET api/pdf/v1/SalaryReport",
            "GET api/v1/Attends/Course/{StudentPermissionId}",
            "GET api/v1/Attends/{StudentPermissionId}",
            "GET api/v1/Classroom/{classroomId}",
            "GET api/v1/Classrooms",
            "GET api/v1/CourseTypes",
            "GET api/v1/Courses",
            "GET api/v1/Roles",
            "GET api/v1/Schedule/{scheduleId}",
            "GET api/v1/Students",
            "GET api/v1/Teachers",
            "GET api/v1/User/TempDoorSetting",
            "GET api/v1/User/TempDoorSetting54",
            "GET api/v1/Users/Door/{GroupId}",
            "GET api/v1/Users/StudentTypeCount",
            "GET api/v1/UsersOptions",
            "GET api/v2/Course/{CourseId}",
            "GET api/v2/Courses",
            "POST api/v1/Attend",
            "POST api/v1/Classroom",
            "POST api/v1/Course",
            "POST api/v1/CourseType",
            "POST api/v1/StudentPermissions",
            "POST api/v1/User",
            "POST api/v1/User/AddChild",
            "POST api/v1/User/RemoveChild",
            "POST api/v1/Users",
            "POST api/v1/Userss",
            "POST api/v2/CopyCourse",
            "POST api/v2/Course",
            "POST api/v2/Students",
            "POST api/v2/Teachers",
            "POST api/v2/User",
            "POST api/v2/User/{UserId}",
            "POST api/v2/Users",
        };

        private static readonly int[] Rejected = { 401, 403, 404 };

        private List<(string Key, string Method, string Template)> ControllerEndpoints()
        {
            var ds = factory.Services.GetRequiredService<EndpointDataSource>();
            var list = new List<(string, string, string)>();
            foreach (var ep in ds.Endpoints.OfType<RouteEndpoint>())
            {
                if (ep.Metadata.GetMetadata<ControllerActionDescriptor>() == null) continue;
                var methods = ep.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? new[] { "GET" };
                foreach (var m in methods)
                {
                    var tpl = ep.RoutePattern.RawText.TrimStart('/');
                    list.Add(($"{m} {tpl}", m, tpl));
                }
            }
            return list;
        }

        private static string Fill(string template) =>
            System.Text.RegularExpressions.Regex.Replace(template, @"\{[^}]+\}", "1");

        private async Task<HttpStatusCode> SendAnonymous(string method, string template)
        {
            var client = factory.CreateClient(new() { AllowAutoRedirect = false });
            var req = new HttpRequestMessage(new HttpMethod(method), "/" + Fill(template));
            if (method is "POST" or "PUT" or "PATCH")
                req.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            try
            {
                var res = await client.SendAsync(req);
                return res.StatusCode;
            }
            catch (Exception)
            {
                // TestServer 直接拋出 handler 未接住的例外：代表已通過授權、進到 action
                return HttpStatusCode.InternalServerError;
            }
        }

        [Fact]
        public void TestHost_HasNoQuartzScheduler()
        {
            var hosted = factory.Services.GetServices<IHostedService>().Select(h => h.GetType().FullName ?? "").ToList();
            Assert.DoesNotContain(hosted, n => n.Contains("Quartz"));
        }

        [Fact]
        public void Enumeration_FindsEndpoints()
        {
            var eps = ControllerEndpoints();
            output.WriteLine($"controller endpoints: {eps.Count}");
            Assert.True(eps.Count > 50, "端點列舉異常（觀測點看不到已知端點）");
        }

        [Fact]
        public async Task AllEndpoints_RejectAnonymous_ExceptWhitelistAndKnown()
        {
            var failures = new List<string>();
            foreach (var (key, method, tpl) in ControllerEndpoints())
            {
                if (PublicWhitelist.Contains(key) || KnownUnprotected.Contains(key)) continue;
                var code = (int)await SendAnonymous(method, tpl);
                if (!Rejected.Contains(code)) failures.Add($"{code} {key}");
            }
            foreach (var f in failures) output.WriteLine("ANON-REACHABLE " + f);
            Assert.Empty(failures);
        }

        [Fact(Skip = KnownVuln)]
        public async Task KnownUnprotected_ShouldRejectAnonymous()
        {
            var failures = new List<string>();
            foreach (var (key, method, tpl) in ControllerEndpoints().Where(e => KnownUnprotected.Contains(e.Key)))
            {
                var code = (int)await SendAnonymous(method, tpl);
                if (!Rejected.Contains(code)) failures.Add($"{code} {key}");
            }
            Assert.Empty(failures);
        }

        // ---- 對照組（綠） ----

        [Fact]
        public async Task Control_AuthorizeEndpoint_Returns401()
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await SendAnonymous("PATCH", "api/v1/UpdateAttend"));
        }

        // ---- 漏洞重現（紅，commit 時 skip） ----

        [Fact(Skip = KnownVuln)]
        public async Task Vuln_AnonymousCanListAllUsers()
        {
            using (var scope = factory.Services.CreateScope())
            {
                var ctx = scope.ServiceProvider.GetRequiredService<DoorDbContext>();
                ctx.TblUsers.Add(new TblUser { Id = 9001, Username = "authz-victim-0912", DisplayName = "victim", IsEnable = true, CreateTime = DateTime.UtcNow, ModifiedTime = DateTime.UtcNow });
                ctx.SaveChanges();
            }
            var client = factory.CreateClient();
            var res = await client.GetAsync("/api/v1/UsersOptions");
            var body = await res.Content.ReadAsStringAsync();
            output.WriteLine($"status={(int)res.StatusCode} containsVictim={body.Contains("authz-victim-0912")}");
            Assert.Contains((int)res.StatusCode, Rejected);
        }
    }
}
