using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using WorkSphere.Application.Common.Exceptions;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Domain.Constants;
using WorkSphere.Domain.Entities;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Auth;

public interface IAuthService
{
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);
    Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default);
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken = default);
    Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);
    Task<UserProfileDto> RegisterUserAsync(RegisterUserRequest request, CancellationToken cancellationToken = default);
    Task<UserProfileDto> GetCurrentUserProfileAsync(CancellationToken cancellationToken = default);
}

public class AuthService : IAuthService
{
    private readonly IApplicationDbContext _context;
    private readonly ITokenService _tokenService;
    private readonly IPasswordHashService _passwordHasher;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;
    private readonly IEmailService _emailService;

    public AuthService(
        IApplicationDbContext context,
        ITokenService tokenService,
        IPasswordHashService passwordHasher,
        ICurrentUserService currentUser,
        IAuditService auditService,
        IEmailService emailService)
    {
        _context = context;
        _tokenService = tokenService;
        _passwordHasher = passwordHasher;
        _currentUser = currentUser;
        _auditService = auditService;
        _emailService = emailService;
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var user = await _context.Users
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null)
        {
            await RecordLoginHistoryAsync(null, request.Email, false, "User not found", cancellationToken);
            throw new UnauthorizedException("Invalid email or password.");
        }

        if (!user.IsActive)
        {
            await RecordLoginHistoryAsync(user.Id, user.Email, false, "Account is inactive", cancellationToken);
            throw new UnauthorizedException("Account is deactivated. Please contact an administrator.");
        }

        if (user.IsLockedOut && user.LockoutEnd > DateTime.UtcNow)
        {
            await RecordLoginHistoryAsync(user.Id, user.Email, false, "Account locked out", cancellationToken);
            throw new UnauthorizedException("Account is temporarily locked due to multiple failed login attempts.");
        }

        if (!_passwordHasher.VerifyPassword(user, user.PasswordHash, request.Password))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= 5)
            {
                user.IsLockedOut = true;
                user.LockoutEnd = DateTime.UtcNow.AddMinutes(15);
            }

            await _context.SaveChangesAsync(cancellationToken);
            await RecordLoginHistoryAsync(user.Id, user.Email, false, "Invalid password", cancellationToken);
            await _auditService.LogAsync(AuditAction.LoginFailed, nameof(User), user.Id.ToString(), userId: user.Id, userEmail: user.Email, cancellationToken: cancellationToken);
            throw new UnauthorizedException("Invalid email or password.");
        }

        user.FailedLoginCount = 0;
        user.IsLockedOut = false;
        user.LockoutEnd = null;

        var roles = user.UserRoles.Select(ur => ur.Role.Name).Distinct().ToList();
        var permissions = user.UserRoles
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.Permission.Code)
            .Distinct()
            .ToList();

        var (accessToken, jwtId, expiresAt) = _tokenService.GenerateAccessToken(user, roles, permissions);
        var rawRefreshToken = _tokenService.GenerateRefreshToken();
        var refreshTokenHash = _tokenService.HashToken(rawRefreshToken);

        _context.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshTokenHash,
            JwtId = jwtId,
            DeviceInfo = request.DeviceInfo ?? _currentUser.UserAgent,
            IpAddress = _currentUser.IpAddress,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(cancellationToken);
        await RecordLoginHistoryAsync(user.Id, user.Email, true, null, cancellationToken);
        await _auditService.LogAsync(AuditAction.Login, nameof(User), user.Id.ToString(), userId: user.Id, userEmail: user.Email, cancellationToken: cancellationToken);

        return new AuthResponse(
            accessToken,
            rawRefreshToken,
            expiresAt,
            new UserProfileDto(user.Id, user.Email, user.FullName, user.AvatarUrl, roles, permissions));
    }

    public async Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var tokenHash = _tokenService.HashToken(request.RefreshToken);
        var existingToken = await _context.RefreshTokens
            .Include(rt => rt.User)
                .ThenInclude(u => u.UserRoles)
                    .ThenInclude(ur => ur.Role)
                        .ThenInclude(r => r.RolePermissions)
                            .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

        if (existingToken is null)
        {
            throw new UnauthorizedException("Invalid refresh token.");
        }

        // Reuse detection: if a revoked token is presented again, revoke all active tokens for this user
        if (existingToken.IsRevoked)
        {
            var activeTokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == existingToken.UserId && !rt.IsRevoked)
                .ToListAsync(cancellationToken);

            foreach (var token in activeTokens)
            {
                token.IsRevoked = true;
                token.RevokedAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync(cancellationToken);
            await _auditService.LogAsync(AuditAction.TokenRevoked, nameof(RefreshToken), existingToken.Id.ToString(),
                newValues: new { Reason = "Refresh token reuse detected" },
                userId: existingToken.UserId, userEmail: existingToken.User.Email, cancellationToken: cancellationToken);

            throw new UnauthorizedException("Refresh token has been revoked. Please log in again.");
        }

        if (existingToken.IsExpired || !existingToken.User.IsActive)
        {
            throw new UnauthorizedException("Refresh token has expired or user is inactive.");
        }

        var user = existingToken.User;
        var roles = user.UserRoles.Select(ur => ur.Role.Name).Distinct().ToList();
        var permissions = user.UserRoles
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.Permission.Code)
            .Distinct()
            .ToList();

        var (accessToken, jwtId, expiresAt) = _tokenService.GenerateAccessToken(user, roles, permissions);
        var newRawRefreshToken = _tokenService.GenerateRefreshToken();
        var newRefreshTokenHash = _tokenService.HashToken(newRawRefreshToken);

        // Rotate: revoke old token and link replacement
        existingToken.IsRevoked = true;
        existingToken.RevokedAt = DateTime.UtcNow;
        existingToken.ReplacedByTokenHash = newRefreshTokenHash;

        _context.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newRefreshTokenHash,
            JwtId = jwtId,
            DeviceInfo = existingToken.DeviceInfo ?? _currentUser.UserAgent,
            IpAddress = _currentUser.IpAddress,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(cancellationToken);

        return new AuthResponse(
            accessToken,
            newRawRefreshToken,
            expiresAt,
            new UserProfileDto(user.Id, user.Email, user.FullName, user.AvatarUrl, roles, permissions));
    }

    public async Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedException();

        if (request.LogoutAllDevices)
        {
            var tokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == userId && !rt.IsRevoked)
                .ToListAsync(cancellationToken);

            foreach (var t in tokens)
            {
                t.IsRevoked = true;
                t.RevokedAt = DateTime.UtcNow;
            }
        }
        else if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            var hash = _tokenService.HashToken(request.RefreshToken);
            var token = await _context.RefreshTokens
                .FirstOrDefaultAsync(rt => rt.TokenHash == hash && rt.UserId == userId, cancellationToken);

            if (token is not null && !token.IsRevoked)
            {
                token.IsRevoked = true;
                token.RevokedAt = DateTime.UtcNow;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.Logout, nameof(User), userId.ToString(), cancellationToken: cancellationToken);
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedException();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), userId);

        if (!_passwordHasher.VerifyPassword(user, user.PasswordHash, request.CurrentPassword))
        {
            throw new BadRequestException("Current password is incorrect.");
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, request.NewPassword);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.UpdatedAt = DateTime.UtcNow;

        // Revoke all refresh tokens on password change
        var tokens = await _context.RefreshTokens
            .Where(rt => rt.UserId == user.Id && !rt.IsRevoked)
            .ToListAsync(cancellationToken);
        foreach (var t in tokens)
        {
            t.IsRevoked = true;
            t.RevokedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.PasswordChanged, nameof(User), user.Id.ToString(), cancellationToken: cancellationToken);
    }

    public async Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null)
        {
            return new ForgotPasswordResponse("If an account with that email exists, a password reset link has been sent.");
        }

        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        user.PasswordResetTokenHash = _tokenService.HashToken(rawToken);
        user.PasswordResetTokenExpiresAt = DateTime.UtcNow.AddHours(1);
        await _context.SaveChangesAsync(cancellationToken);

        await _emailService.SendEmailAsync(
            user.Email,
            "WorkSphere Password Reset",
            $"<p>Use this token to reset your password: <strong>{rawToken}</strong></p>",
            cancellationToken);

        return new ForgotPasswordResponse("If an account with that email exists, a password reset link has been sent.", rawToken);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var tokenHash = _tokenService.HashToken(request.Token);

        var user = await _context.Users.FirstOrDefaultAsync(
            u => u.NormalizedEmail == normalizedEmail && u.PasswordResetTokenHash == tokenHash,
            cancellationToken);

        if (user is null || user.PasswordResetTokenExpiresAt < DateTime.UtcNow)
        {
            throw new BadRequestException("Invalid or expired password reset token.");
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, request.NewPassword);
        user.PasswordResetTokenHash = null;
        user.PasswordResetTokenExpiresAt = null;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.PasswordChanged, nameof(User), user.Id.ToString(),
            newValues: new { Via = "ResetPassword" }, userId: user.Id, userEmail: user.Email, cancellationToken: cancellationToken);
    }

    public async Task<UserProfileDto> RegisterUserAsync(RegisterUserRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var exists = await _context.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        if (exists)
        {
            throw new ConflictException($"A user with email '{request.Email}' already exists.");
        }

        var user = new User
        {
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            FullName = request.FullName.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        _context.Users.Add(user);

        var roleIds = request.RoleIds is { Count: > 0 }
            ? request.RoleIds
            : await _context.Roles
                .Where(r => r.NormalizedName == SystemRoles.Employee.ToUpperInvariant())
                .Select(r => r.Id)
                .ToListAsync(cancellationToken);

        foreach (var roleId in roleIds.Distinct())
        {
            _context.UserRoles.Add(new UserRole
            {
                UserId = user.Id,
                RoleId = roleId,
                AssignedBy = _currentUser.Email ?? "System"
            });
        }

        _context.NotificationPreferences.Add(new NotificationPreference { UserId = user.Id });

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.Create, nameof(User), user.Id.ToString(),
            newValues: new { user.Email, user.FullName }, cancellationToken: cancellationToken);

        var roles = await _context.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .Select(ur => ur.Role.Name)
            .ToListAsync(cancellationToken);

        var permissions = await _context.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.Permission.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        return new UserProfileDto(user.Id, user.Email, user.FullName, user.AvatarUrl, roles, permissions);
    }

    public async Task<UserProfileDto> GetCurrentUserProfileAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedException();
        var user = await _context.Users
            .AsNoTracking()
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), userId);

        var roles = user.UserRoles.Select(ur => ur.Role.Name).Distinct().ToList();
        var permissions = user.UserRoles
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.Permission.Code)
            .Distinct()
            .ToList();

        return new UserProfileDto(user.Id, user.Email, user.FullName, user.AvatarUrl, roles, permissions);
    }

    private async Task RecordLoginHistoryAsync(Guid? userId, string email, bool isSuccess, string? reason, CancellationToken cancellationToken)
    {
        _context.LoginHistories.Add(new LoginHistory
        {
            UserId = userId,
            Email = email,
            IpAddress = _currentUser.IpAddress,
            UserAgent = _currentUser.UserAgent,
            IsSuccess = isSuccess,
            FailureReason = reason,
            LoginAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(cancellationToken);
    }
}
