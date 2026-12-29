namespace WorkSphere.Application.Features.Auth;

public record LoginRequest(string Email, string Password, string? DeviceInfo = null);

public record RefreshTokenRequest(string RefreshToken);

public record LogoutRequest(string? RefreshToken, bool LogoutAllDevices = false);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public record ForgotPasswordRequest(string Email);

public record ResetPasswordRequest(string Email, string Token, string NewPassword);

public record RegisterUserRequest(string Email, string FullName, string Password, List<Guid>? RoleIds = null);

public record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    UserProfileDto User);

public record UserProfileDto(
    Guid Id,
    string Email,
    string FullName,
    string? AvatarUrl,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

public record ForgotPasswordResponse(string Message, string? ResetTokenForDev = null);
