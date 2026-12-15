using System.Security.Claims;
using DoorDB;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace DoorWebApp
{
    internal sealed record UserAccess(int Id, bool IsAdmin)
    {
        public const string AdminPolicy = "Admin";
        private const int RoleAdmin = 1;

        public static async Task<UserAccess?> LoadAsync(DoorDbContext db, ClaimsPrincipal principal)
        {
            if (principal.Identity?.IsAuthenticated != true ||
                !int.TryParse(principal.FindFirst("Id")?.Value, out var id) || id <= 0)
                return null;

            return await db.TblUsers
                .Where(u => u.Id == id && u.IsEnable && !u.IsDelete)
                .Select(u => new UserAccess(u.Id, u.Roles.Any(r => r.Id == RoleAdmin)))
                .SingleOrDefaultAsync();
        }
    }

    internal sealed class AdminRequirement : IAuthorizationRequirement { }

    internal sealed class AdminHandler : AuthorizationHandler<AdminRequirement>
    {
        private readonly DoorDbContext db;

        public AdminHandler(DoorDbContext db) => this.db = db;

        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
        {
            if (await UserAccess.LoadAsync(db, context.User) is { IsAdmin: true })
                context.Succeed(requirement);
        }
    }
}
