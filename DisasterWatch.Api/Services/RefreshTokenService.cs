using System.Security.Cryptography;
using System.Text;
using DisasterWatch.Api.Data;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DisasterWatch.Api.Services;

public class RefreshTokenService : IRefreshTokenService
{
    private readonly DisasterWatchDbContext _context;
    private readonly IConfiguration _configuration;

    public RefreshTokenService(
        DisasterWatchDbContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    // CREATE REFRESH SESSION

    public async Task<RefreshSession> CreateAsync(
        ApplicationUser user,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var refreshDays = _configuration.GetValue(
            "Jwt:RefreshTokenDays", 7);

        var expiresAt = now.AddDays(refreshDays);

        var rawToken = GenerateToken();

        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = HashToken(rawToken),
            FamilyId = Guid.NewGuid().ToString("N"),
            SecurityStamp = user.SecurityStamp ?? string.Empty,
            CreatedAt = now,
            ExpiresAt = expiresAt
        };

        _context.RefreshTokens.Add(refreshToken);

        await _context.SaveChangesAsync(cancellationToken);

        return new RefreshSession(
            rawToken,
            expiresAt,
            user);
    }

    // ROTATE REFRESH TOKEN

    public async Task<RefreshSession?> RotateAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) ||
            token.Length > 256)
        {
            return null;
        }

        var tokenHash = HashToken(token);

        var existingToken = await _context.RefreshTokens
            .AsNoTracking()
            .Include(t => t.User)
            .SingleOrDefaultAsync(
                t => t.TokenHash == tokenHash,
                cancellationToken);

        if (existingToken == null)
        {
            return null;
        }

        var now = DateTime.UtcNow;

        // A rotated token must never be used again.

        if (existingToken.RevokedAt != null)
        {
            await RevokeFamilyAsync(
                existingToken.FamilyId,
                cancellationToken);

            return null;
        }

        if (existingToken.ExpiresAt <= now)
        {
            return null;
        }

        var user = existingToken.User;

        if (!user.IsActive ||
            !user.EmailConfirmed ||
            existingToken.SecurityStamp !=
                (user.SecurityStamp ?? string.Empty) ||
            (user.LockoutEnabled &&
             user.LockoutEnd.HasValue &&
             user.LockoutEnd.Value > DateTimeOffset.UtcNow))
        {
            await RevokeFamilyAsync(
                existingToken.FamilyId,
                cancellationToken);

            return null;
        }

        var newRawToken = GenerateToken();

        var newTokenHash = HashToken(newRawToken);

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                cancellationToken);

        // Atomically consume the previous refresh token.

        var updatedRows = await _context.RefreshTokens
            .Where(t =>
                t.Id == existingToken.Id &&
                t.RevokedAt == null &&
                t.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        t => t.RevokedAt,
                        (DateTime?)now)
                    .SetProperty(
                        t => t.ReplacedByTokenHash,
                        newTokenHash),
                cancellationToken);

        if (updatedRows != 1)
        {
            await transaction.RollbackAsync(
                cancellationToken);

            await RevokeFamilyAsync(
                existingToken.FamilyId,
                cancellationToken);

            return null;
        }

        var replacement = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newTokenHash,
            FamilyId = existingToken.FamilyId,
            SecurityStamp = existingToken.SecurityStamp,
            CreatedAt = now,

            // Preserve the original session expiry.

            ExpiresAt = existingToken.ExpiresAt
        };

        _context.RefreshTokens.Add(replacement);

        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new RefreshSession(
            newRawToken,
            replacement.ExpiresAt,
            user);
    }

    // REVOKE CURRENT SESSION

    public async Task RevokeAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) ||
            token.Length > 256)
        {
            return;
        }

        var tokenHash = HashToken(token);

        var existingToken = await _context.RefreshTokens
            .AsNoTracking()
            .SingleOrDefaultAsync(
                t => t.TokenHash == tokenHash,
                cancellationToken);

        if (existingToken == null)
        {
            return;
        }

        await RevokeFamilyAsync(
            existingToken.FamilyId,
            cancellationToken);
    }

    // REVOKE ALL USER SESSIONS
    // Used after password reset or password change.

    public async Task RevokeAllForUserAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        var now = DateTime.UtcNow;

        await _context.RefreshTokens
            .Where(t =>
                t.UserId == userId &&
                t.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    t => t.RevokedAt,
                    (DateTime?)now),
                cancellationToken);
    }

    // REVOKE TOKEN FAMILY

    private async Task RevokeFamilyAsync(
        string familyId,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        await _context.RefreshTokens
            .Where(t =>
                t.FamilyId == familyId &&
                t.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    t => t.RevokedAt,
                    (DateTime?)now),
                cancellationToken);
    }

    // GENERATE SECURE RANDOM TOKEN

    private static string GenerateToken()
    {
        return Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(64))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    // HASH TOKEN BEFORE DATABASE STORAGE

    private static string HashToken(string token)
    {
        var bytes = Encoding.UTF8.GetBytes(token);

        return Convert.ToHexString(
            SHA256.HashData(bytes));
    }
}