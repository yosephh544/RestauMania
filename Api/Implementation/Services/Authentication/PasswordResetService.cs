using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Authentication;
using RestaurantManagement.Implementation.Interfaces.Authentication;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Identity;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Common.Tenancy;

namespace RestaurantManagement.Implementation.Services.Authentication;

public class PasswordResetService : IPasswordResetService
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromHours(2);
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly RestaurantDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly ITenantContext _tenant;
    private readonly IAuditLog? _auditLog;

    public PasswordResetService(RestaurantDbContext dbContext, ICurrentUserService currentUserService, ITenantContext tenant,
        IAuditLog? auditLog = null)
    {
        _auditLog = auditLog;
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _tenant = tenant;
    }

    /// <summary>
    /// Reset requests are not tenant-scoped rows, so limit them to staff of the caller's
    /// restaurant explicitly. Only the platform SuperAdmin without a selected restaurant sees all.
    /// </summary>
    private IQueryable<PasswordResetRequest> RequestsInScope()
    {
        var query = _dbContext.PasswordResetRequests.AsQueryable();
        if (_tenant.HasTenant)
        {
            var restaurantId = _tenant.RestaurantId;
            return query.Where(r => r.User.RestaurantId == restaurantId);
        }

        return _tenant.IsSuperAdmin ? query : query.Where(_ => false);
    }

    public async Task RequestAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        var username = request.Username.Trim().ToLowerInvariant();
        // Anonymous reset requests have no tenant selected yet; search globally.
        var user = await _dbContext.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Username == username && u.IsActive, ct);
        if (user is null)
            return;

        var now = DateTime.UtcNow;
        var open = await _dbContext.PasswordResetRequests
            .Where(r => r.UserId == user.Id &&
                        (r.Status == PasswordResetStatus.Pending || r.Status == PasswordResetStatus.Approved))
            .OrderByDescending(r => r.RequestedAt)
            .FirstOrDefaultAsync(ct);

        if (open is not null)
        {
            // An approved, still-valid code already exists; asking again changes nothing.
            if (open.Status == PasswordResetStatus.Approved && open.CodeExpiresAt > now)
                return;

            if (open.Status == PasswordResetStatus.Pending)
            {
                open.RequestedAt = now;
                await _dbContext.SaveChangesAsync(ct);
                return;
            }

            open.Status = PasswordResetStatus.Cancelled;
            open.CancelledAt = now;
        }

        _dbContext.PasswordResetRequests.Add(new PasswordResetRequest
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Status = PasswordResetStatus.Pending,
            RequestedAt = now
        });
        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PasswordResetRequestResponse>> ListAsync(string? status, CancellationToken ct = default)
    {
        var query = RequestsInScope()
            .AsNoTracking()
            .Include(r => r.User)
                .ThenInclude(u => u.RoleEntity)
            .Include(r => r.ApprovedBy)
            .AsQueryable();

        var normalized = (status ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized is "" or QueryFilters.Open or QueryFilters.Active)
        {
            query = query.Where(r => r.Status == PasswordResetStatus.Pending || r.Status == PasswordResetStatus.Approved);
        }
        else if (normalized != QueryFilters.All && Enum.TryParse<PasswordResetStatus>(normalized, true, out var parsed))
        {
            query = query.Where(r => r.Status == parsed);
        }

        var rows = await query
            .OrderByDescending(r => r.RequestedAt)
            .Take(100)
            .ToListAsync(ct);

        var actorRole = _currentUserService.Role;
        rows = rows
            .Where(r => RoleHierarchy.CanManage(actorRole, r.User.RoleEntity?.Name ?? r.User.Role.ToString()))
            .ToList();

        return rows.Select(r => new PasswordResetRequestResponse
        {
            Id = r.Id,
            UserId = r.UserId,
            FullName = r.User.FullName,
            Username = r.User.Username,
            Phone = r.User.Phone,
            Role = r.User.RoleEntity?.Name ?? r.User.Role.ToString(),
            Status = r.Status.ToWire(),
            RequestedAt = r.RequestedAt,
            ApprovedAt = r.ApprovedAt,
            ApprovedByName = r.ApprovedBy?.FullName,
            CodeExpiresAt = r.CodeExpiresAt,
            CompletedAt = r.CompletedAt
        }).ToList();
    }

    public async Task<ApprovePasswordResetResponse> ApproveAsync(Guid requestId, CancellationToken ct = default)
    {
        var request = await RequestsInScope()
            .Include(r => r.User)
                .ThenInclude(u => u.RoleEntity)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct)
            ?? throw new NotFoundException("Password reset request", requestId);

        if (request.Status != PasswordResetStatus.Pending)
            throw new ValidationException("Status", "This request is no longer waiting for approval.");

        if (!request.User.IsActive)
            throw new ValidationException("Status", "The staff account is deactivated. Activate it first.");

        var targetRoleName = request.User.RoleEntity?.Name ?? request.User.Role.ToString();
        if (!RoleHierarchy.CanManage(_currentUserService.Role, targetRoleName))
            throw new ForbiddenException("You cannot approve a reset for an account at or above your own role.");

        var code = GenerateCode();
        var now = DateTime.UtcNow;

        request.Status = PasswordResetStatus.Approved;
        request.ApprovedAt = now;
        request.ApprovedByUserId = _currentUserService.UserId;
        request.CodeHash = Hash(code);
        request.CodeExpiresAt = now.Add(CodeLifetime);
        request.Attempts = 0;

        await _dbContext.SaveChangesAsync(ct);

        return new ApprovePasswordResetResponse
        {
            Id = request.Id,
            Username = request.User.Username,
            Code = code,
            CodeExpiresAt = request.CodeExpiresAt.Value
        };
    }

    public async Task DismissAsync(Guid requestId, CancellationToken ct = default)
    {
        var request = await RequestsInScope()
            .Include(r => r.User)
                .ThenInclude(u => u.RoleEntity)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct)
            ?? throw new NotFoundException("Password reset request", requestId);

        var targetRoleName = request.User.RoleEntity?.Name ?? request.User.Role.ToString();
        if (!RoleHierarchy.CanManage(_currentUserService.Role, targetRoleName))
            throw new ForbiddenException("You cannot dismiss a reset for an account at or above your own role.");

        if (request.Status is not (PasswordResetStatus.Pending or PasswordResetStatus.Approved))
            return;

        request.Status = PasswordResetStatus.Cancelled;
        request.CancelledAt = DateTime.UtcNow;
        request.CodeHash = null;
        await _dbContext.SaveChangesAsync(ct);
    }

    private ValidationException Refused(string username, string reason)
    {
        _auditLog?.Security("password_reset.redeem", "failed", username, detail: reason);
        return new ValidationException("Code", "Invalid or expired reset code.");
    }

    public async Task<PasswordResetRedeemedResponse> RedeemAsync(RedeemPasswordResetRequest request, CancellationToken ct = default)
    {
        var username = request.Username.Trim().ToLowerInvariant();
        var now = DateTime.UtcNow;

        var user = await _dbContext.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Username == username && u.IsActive, ct)
            ?? throw Refused(username, "unknown or inactive username");

        var reset = await _dbContext.PasswordResetRequests
            .Where(r => r.UserId == user.Id && r.Status == PasswordResetStatus.Approved)
            .OrderByDescending(r => r.ApprovedAt)
            .FirstOrDefaultAsync(ct);

        if (reset is null || reset.CodeHash is null || reset.CodeExpiresAt is null || reset.CodeExpiresAt <= now)
        {
            _auditLog?.Security("password_reset.redeem", "failed", username, user.Id, "no valid approved code");
            throw new ValidationException("Code", "Invalid or expired reset code. Ask your manager for a new one.");
        }

        if (!HashMatches(reset.CodeHash, NormalizeCode(request.Code)))
        {
            reset.Attempts += 1;
            if (reset.Attempts >= MaxAttempts)
            {
                reset.Status = PasswordResetStatus.Cancelled;
                reset.CancelledAt = now;
                reset.CodeHash = null;
            }
            await _dbContext.SaveChangesAsync(ct);
            _auditLog?.Security("password_reset.redeem", "failed", username, user.Id, $"wrong code (attempt {reset.Attempts})");
            throw new ValidationException("Code", "Invalid or expired reset code.");
        }

        user.PasswordHash = CredentialHasher.Hash(request.NewPassword);
        user.UpdatedAt = now;

        reset.Status = PasswordResetStatus.Completed;
        reset.CompletedAt = now;
        reset.CodeHash = null;

        // A forgotten password means any old session may be in someone else's hands.
        await _dbContext.RevokeActiveRefreshTokensAsync(user.Id, RefreshTokenRevokeReasons.PasswordReset, ct, now);

        await _dbContext.SaveChangesAsync(ct);
        _auditLog?.Security("password_reset.redeem", "success", user.Username, user.Id);
        return new PasswordResetRedeemedResponse { Username = user.Username };
    }

    private static string GenerateCode()
    {
        var chars = new char[8];
        for (var i = 0; i < chars.Length; i += 1)
            chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
        return $"{new string(chars, 0, 4)}-{new string(chars, 4, 4)}";
    }

    private static string NormalizeCode(string code) =>
        new(code.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    /// <summary>Reset codes are short, so they get the same slow Argon2id hash as passwords.</summary>
    private static string Hash(string code) => CredentialHasher.Hash(NormalizeCode(code));

    private static bool HashMatches(string stored, string normalizedCode)
    {
        if (!IsLegacySha256(stored))
            return CredentialHasher.Verify(normalizedCode, stored);

        // Codes issued before the Argon2id switch (64 hex chars, SHA-256); they expire quickly.
        var computed = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedCode)));
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(computed),
            Encoding.ASCII.GetBytes(stored));
    }

    private static bool IsLegacySha256(string stored) =>
        stored.Length == 64 && stored.All(Uri.IsHexDigit);
}
