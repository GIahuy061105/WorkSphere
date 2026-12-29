using Microsoft.EntityFrameworkCore;
using Moq;
using WorkSphere.Application.Common.Exceptions;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Application.Features.Auth;
using WorkSphere.Domain.Entities;
using WorkSphere.Infrastructure.Identity;
using WorkSphere.Infrastructure.Persistence;
using WorkSphere.Infrastructure.Persistence.Seed;

namespace WorkSphere.UnitTests.Services;

public class AuthServiceTests
{
    private static WorkSphereDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<WorkSphereDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new WorkSphereDbContext(options);
    }

    private static AuthService CreateAuthService(WorkSphereDbContext context)
    {
        var tokenService = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(new JwtSettings()));
        var passwordHasher = new PasswordHashService();
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.IpAddress).Returns("127.0.0.1");
        currentUser.Setup(x => x.UserAgent).Returns("xUnit");
        var audit = new Mock<IAuditService>();
        var email = new Mock<IEmailService>();

        return new AuthService(context, tokenService, passwordHasher, currentUser.Object, audit.Object, email.Object);
    }

    [Fact]
    public async Task LoginAsync_WithValidCredentials_ReturnsTokensAndProfile()
    {
        await using var context = CreateDbContext();
        var hasher = new PasswordHashService();
        await DbInitializer.SeedAsync(context, hasher);
        var sut = CreateAuthService(context);

        var result = await sut.LoginAsync(new LoginRequest("admin@worksphere.local", "Admin@123"));

        Assert.NotNull(result);
        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(result.RefreshToken));
        Assert.Equal("admin@worksphere.local", result.User.Email);
        Assert.Contains("Super Admin", result.User.Roles);
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_ThrowsUnauthorizedException()
    {
        await using var context = CreateDbContext();
        await DbInitializer.SeedAsync(context, new PasswordHashService());
        var sut = CreateAuthService(context);

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            sut.LoginAsync(new LoginRequest("admin@worksphere.local", "WrongPass!")));
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenReusedAfterRotation_RevokesAllAndThrowsUnauthorized()
    {
        await using var context = CreateDbContext();
        await DbInitializer.SeedAsync(context, new PasswordHashService());
        var sut = CreateAuthService(context);

        var login = await sut.LoginAsync(new LoginRequest("admin@worksphere.local", "Admin@123"));
        var rotated = await sut.RefreshTokenAsync(new RefreshTokenRequest(login.RefreshToken));

        Assert.NotEqual(login.RefreshToken, rotated.RefreshToken);

        // Reuse old revoked refresh token -> must fail and revoke active tokens
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            sut.RefreshTokenAsync(new RefreshTokenRequest(login.RefreshToken)));

        var activeTokens = await context.RefreshTokens.CountAsync(rt => !rt.IsRevoked);
        Assert.Equal(0, activeTokens);
    }
}
