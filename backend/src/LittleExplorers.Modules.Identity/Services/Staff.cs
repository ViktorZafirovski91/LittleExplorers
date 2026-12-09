using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Domain;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LittleExplorers.Modules.Identity.Services;

internal sealed class StaffDirectory(IdentityDb db) : IStaffDirectory
{
    public async Task<bool> AnotherReviewerExistsAsync(Guid excludeUserId, CancellationToken ct = default)
    {
        var roleIds = db.Roles.Where(r => r.Name == StaffRoles.Reviewer || r.Name == StaffRoles.Admin).Select(r => r.Id);
        return await db.UserRoles.AnyAsync(ur => ur.UserId != excludeUserId && roleIds.Contains(ur.RoleId), ct);
    }
}

internal static class StaffAccounts
{
    public static async Task EnsureRolesAsync(RoleManager<IdentityRole<Guid>> roles)
    {
        foreach (var name in StaffRoles.All)
            if (!await roles.RoleExistsAsync(name)) await roles.CreateAsync(new IdentityRole<Guid>(name));
    }
}

/// <summary>
/// Creates the first Admin from configuration (Identity:BootstrapAdmin:Email / Password) when no Admin exists.
/// Supply the password through an environment variable or user-secrets, never a committed file.
/// Does nothing (and touches no database) when the settings are absent.
/// </summary>
internal sealed class StaffBootstrapper(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        var email = config["Identity:BootstrapAdmin:Email"];
        var password = config["Identity:BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        using var scope = scopes.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<FamilyAccount>>();
        await StaffAccounts.EnsureRolesAsync(scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>());
        if ((await users.GetUsersInRoleAsync(StaffRoles.Admin)).Count > 0) return;

        var admin = await users.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new FamilyAccount { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true, CreatedAt = clock.GetUtcNow() };
            var created = await users.CreateAsync(admin, password);
            if (!created.Succeeded)
                throw new InvalidOperationException("Bootstrap admin could not be created: " + string.Join("; ", created.Errors.Select(e => e.Code)));
        }
        await users.AddToRoleAsync(admin, StaffRoles.Admin);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
