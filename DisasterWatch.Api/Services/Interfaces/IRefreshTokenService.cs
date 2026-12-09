using DisasterWatch.Api.Models;

namespace DisasterWatch.Api.Services.Interfaces;

public record RefreshSession(
    string Token,
    DateTime ExpiresAt,
    ApplicationUser User);

public interface IRefreshTokenService
{
    Task<RefreshSession> CreateAsync(
        ApplicationUser user,
        CancellationToken cancellationToken = default);

    Task<RefreshSession?> RotateAsync(
        string token,
        CancellationToken cancellationToken = default);

    Task RevokeAsync(
        string token,
        CancellationToken cancellationToken = default);

    Task RevokeAllForUserAsync(
        string userId,
        CancellationToken cancellationToken = default);
}