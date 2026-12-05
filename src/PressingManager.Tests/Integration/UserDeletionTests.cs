using Microsoft.EntityFrameworkCore;
using PressingManager.Core.Common;
using PressingManager.Core.DTOs;
using PressingManager.Core.Enums;
using PressingManager.Tests.Unit;

namespace PressingManager.Tests.Integration;

public sealed class UserDeletionTests : IDisposable
{
    private readonly AuthTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    [Fact]
    public async Task Delete_NonAdministrators_AreDenied()
    {
        _ctx.SignInAs(UserRole.Cashier);

        await Assert.ThrowsAsync<PermissionDeniedException>(() => _ctx.Users.DeleteAsync(1));
    }

    [Fact]
    public async Task Delete_RemovesAnAccountThatWasNeverUsed_AndIsAudited()
    {
        await _ctx.SeedAdminAndSignInAsync();
        var marie = await _ctx.Users.CreateAsync(
            new CreateUserDto("Marie Claire", "marie", "Secret123", UserRole.FrontDesk));

        await _ctx.Users.DeleteAsync(marie.Id);

        Assert.DoesNotContain(await _ctx.Users.GetAllAsync(), u => u.Id == marie.Id);

        await using var db = _ctx.Db.CreateDbContext();
        Assert.Contains(await db.AuditLogs.ToListAsync(), a => a.Action == AuditActions.UserDeleted);
    }

    [Fact]
    public async Task Delete_RefusesAnAccountThatAlreadyHasHistory()
    {
        var admin = await _ctx.SeedAdminAndSignInAsync();
        var marie = await _ctx.Users.CreateAsync(
            new CreateUserDto("Marie Claire", "marie", "Secret123", UserRole.FrontDesk));

        // Sa première connexion écrit dans le journal d'audit : le compte a maintenant un historique.
        await _ctx.Auth.LogoutAsync();
        Assert.True((await _ctx.Auth.LoginAsync("marie", "Secret123")).IsSuccess);
        _ctx.Session.SignIn(admin);

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _ctx.Users.DeleteAsync(marie.Id));

        Assert.Contains("historique", error.Message);
        Assert.Contains(await _ctx.Users.GetAllAsync(), u => u.Id == marie.Id);
    }

    [Fact]
    public async Task Delete_CannotDeleteYourOwnAccount()
    {
        var admin = await _ctx.SeedAdminAndSignInAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() => _ctx.Users.DeleteAsync(admin.Id));
    }

    [Fact]
    public async Task Delete_CannotDeleteTheLastActiveAdministrator()
    {
        var admin = await _ctx.Auth.CreateInitialAdministratorAsync("Admin Test", "admin", AuthTestContext.AdminPassword);
        _ctx.SignInAs(UserRole.Administrator); // un autre administrateur connecté (n° 999)

        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => _ctx.Users.DeleteAsync(admin.Id));

        Assert.Contains("administrateur", error.Message);
    }

    [Fact]
    public async Task Delete_UnknownUser_IsRefused()
    {
        await _ctx.SeedAdminAndSignInAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() => _ctx.Users.DeleteAsync(12345));
    }
}
