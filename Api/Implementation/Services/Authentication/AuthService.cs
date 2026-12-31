using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RestaurantManagement.Implementation.Dtos.Authentication;
using RestaurantManagement.Implementation.Interfaces.Authentication;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Shifts;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Implementation.Services.Common;

namespace RestaurantManagement.Implementation.Services.Authentication;

public class AuthService : IAuthService
{
    private const int MaxFailedAttempts = 5;
    /// <summary>Account-wide limit across all addresses (many times the per-address one).</summary>
    private const int MaxAccountFailedAttempts = 50;
    private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);
    /// <summary>
    /// Two requests (e.g. a duplicated browser tab) can present the same refresh token a moment
    /// apart. Inside this window the late request is refused without treating it as a stolen
    /// token, so the user is not signed out everywhere by an honest race.
    /// </summary>
    private static readonly TimeSpan RotationGraceWindow = TimeSpan.FromSeconds(30);

    private readonly RestaurantDbContext _dbContext;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IShiftService _shiftService;
    private readonly IConfiguration _configuration;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AuthService> _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAuditLog _auditLog;

    public AuthService(
        RestaurantDbContext dbContext,
        IJwtTokenService jwtTokenService,
        ICurrentUserService currentUserService,
        IShiftService shiftService,
        IConfiguration configuration,
        IMemoryCache cache,
        ILogger<AuthService> logger,
        IHttpContextAccessor httpContextAccessor,
        IAuditLog auditLog)
    {
        _auditLog = auditLog;
        _dbContext = dbContext;
        _jwtTokenService = jwtTokenService;
        _currentUserService = currentUserService;
        _shiftService = shiftService;
        _configuration = configuration;
        _cache = cache;
        _logger = logger;
        _httpContextAccessor = httpContextAccessor;
    }

    public Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default) =>
        SignInAsync(request.Username, request.Password, user => user.PasswordHash,
            (user, hash) => user.PasswordHash = hash, "Sign-in", request.DeviceToken, ct);

    public Task<AuthResponse> PinLoginAsync(PinLoginRequest request, CancellationToken ct = default) =>
        SignInAsync(request.Username, request.Pin, user => user.PinHash,
            (user, hash) => user.PinHash = hash, "PIN sign-in", request.DeviceToken, ct, pinSignIn: true);

    /// <summary>
    /// Shared password/PIN sign-in. Unknown users, wrong secrets and deactivated accounts
    /// all answer with the same message, and unknown users still pay for a hash check so
    /// response timing does not reveal which usernames exist.
    /// </summary>
    private async Task<AuthResponse> SignInAsync(
        string rawUsername,
        string secret,
        Func<User, string?> storedHash,
        Action<User, string> upgradeHash,
        string attemptKind,
        string? deviceToken,
        CancellationToken ct,
        bool pinSignIn = false)
    {
        var username = rawUsername.Trim().ToLowerInvariant();
        try
        {
            EnsureNotLocked(username);
        }
        catch (ForbiddenException)
        {
            _auditLog.Security("signin", "refused", username, detail: $"{attemptKind}: locked out");
            throw;
        }

        var user = await UsersWithPermissions()
            .FirstOrDefaultAsync(u => u.Username == username, ct);

        if (user is null)
        {
            CredentialHasher.VerifyDummy(secret);
            RegisterFailure(username);
            _auditLog.Security("signin", "failed", username, detail: $"{attemptKind}: unknown username");
            throw new UnauthorizedException(ErrorMessages.InvalidCredentials);
        }

        var hash = storedHash(user);
        if (!CredentialHasher.Verify(secret, hash))
        {
            RegisterFailure(username);
            _auditLog.Security("signin", "failed", username, user.Id, $"{attemptKind}: wrong credentials");
            throw new UnauthorizedException(ErrorMessages.InvalidCredentials);
        }

        if (!user.IsActive)
        {
            _logger.LogWarning("{AttemptKind} blocked for deactivated account {Username}.", attemptKind, username);
            _auditLog.Security("signin", "refused", username, user.Id, $"{attemptKind}: account deactivated");
            throw new UnauthorizedException(ErrorMessages.InvalidCredentials);
        }

        // A 4-6 digit PIN is too weak for accounts that manage staff, money or settings.
        if (pinSignIn && !Roles.CanUsePin(user.RoleEntity?.Name ?? user.Role.ToString()))
        {
            _logger.LogWarning("PIN sign-in refused for privileged account {Username}.", username);
            _auditLog.Security("signin", "refused", username, user.Id, $"{attemptKind}: PIN not allowed for this role");
            throw new ForbiddenException("This account must sign in with its password.");
        }

        ClearFailures(username);

        // Move bcrypt (or older Argon2) hashes to current Argon2id while the plaintext is at
        // hand; saved together with the new session below.
        if (CredentialHasher.NeedsRehash(hash)
            && System.Text.Encoding.UTF8.GetByteCount(secret) <= CredentialHasher.MaxSecretBytes)
            upgradeHash(user, CredentialHasher.Hash(secret));

        await _shiftService.EnsureCanSignInAsync(user, ct);
        var activeBranchId = await ResolveActiveBranchAsync(user, null, ct);

        var response = await GenerateAuthResponseAsync(user, deviceToken, activeBranchId, ct);
        _auditLog.Security("signin", "success", username, user.Id, attemptKind);
        return response;
    }

    /// <summary>Users across all tenants with their role permissions loaded, for token issuing.</summary>
    private IQueryable<User> UsersWithPermissions() => _dbContext.Users
        .IgnoreQueryFilters()
        .Include(u => u.RoleEntity)
            .ThenInclude(r => r!.RolePermissions)
            .ThenInclude(rp => rp.Permission);

    public async Task<AuthResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        var tokenHash = _jwtTokenService.HashToken(request.RefreshToken);

        var existingToken = await _dbContext.RefreshTokens
            .IgnoreQueryFilters()
            .Include(t => t.User)
                .ThenInclude(u => u.RoleEntity)
                    .ThenInclude(r => r!.RolePermissions)
                    .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct)
            ?? throw new UnauthorizedException(ErrorMessages.InvalidToken);

        // A rotated token being presented again means it leaked. Kill the whole
        // family instead of just rejecting this request.
        if (existingToken.IsRevoked
            && existingToken.RevokedReason == RefreshTokenRevokeReasons.Rotated
            && existingToken.RevokedAt >= DateTime.UtcNow - RotationGraceWindow)
        {
            throw new UnauthorizedException(ErrorMessages.TokenExpired);
        }

        if (existingToken.IsRevoked)
        {
            await _dbContext.RevokeActiveRefreshTokensAsync(existingToken.UserId, RefreshTokenRevokeReasons.ReuseDetected, ct);
            await _dbContext.SaveChangesAsync(ct);
            _logger.LogWarning("Refresh token reuse detected for user {UserId}; all sessions revoked.", existingToken.UserId);
            _auditLog.Security("session.token_reuse", "revoked", existingToken.User?.Username, existingToken.UserId,
                "a used refresh token was presented again; all sessions ended");
            throw new UnauthorizedException(ErrorMessages.TokenExpired);
        }

        if (existingToken.ExpiresAt < DateTime.UtcNow)
            throw new UnauthorizedException(ErrorMessages.TokenExpired);

        if (!existingToken.User.IsActive)
            throw new ForbiddenException(ErrorMessages.UserDeactivated);

        await _shiftService.EnsureCanSignInAsync(existingToken.User, ct);

        // Rotate token: revoke old token
        existingToken.Revoke(RefreshTokenRevokeReasons.Rotated);

        var activeBranchId = await ResolveActiveBranchAsync(existingToken.User, existingToken.ActiveBranchId, ct);
        // The rotated token keeps the original deadline, so a session cannot be stretched past
        // Jwt:MaxSessionHours by refreshing.
        return await GenerateAuthResponseAsync(existingToken.User, existingToken.DeviceToken, activeBranchId, ct,
            sessionExpiresAt: existingToken.ExpiresAt);
    }

    public async Task<AuthResponse> SwitchBranchAsync(SwitchBranchRequest request, CancellationToken ct = default)
    {
        var userId = _currentUserService.RequireUserId();

        var user = await UsersWithPermissions()
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new UnauthorizedException(ErrorMessages.InvalidToken);

        if (!user.IsActive)
            throw new ForbiddenException(ErrorMessages.UserDeactivated);

        var role = user.RoleEntity?.Name ?? user.Role.ToString();
        if (role is not (Roles.Owner or Roles.Manager or Roles.SuperAdmin))
            throw new ForbiddenException("Only owners and managers can switch branches.");

        var activeBranchId = await ResolveActiveBranchAsync(user, request.BranchId, ct);

        // Switching branch continues the current session: retire its refresh token and keep
        // its deadline instead of opening a second, fresh session.
        DateTime? sessionExpiresAt = null;
        var sessionClaim = _httpContextAccessor.HttpContext?.User.FindFirst(SessionClaimNames.SessionId)?.Value;
        if (Guid.TryParse(sessionClaim, out var sessionId))
        {
            var current = await _dbContext.RefreshTokens
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.Id == sessionId && t.UserId == userId, ct);
            if (current is not null)
            {
                sessionExpiresAt = current.ExpiresAt;
                if (!current.IsRevoked)
                    current.Revoke(RefreshTokenRevokeReasons.Rotated);
            }
        }

        return await GenerateAuthResponseAsync(user, null, activeBranchId, ct, sessionExpiresAt);
    }

    public async Task LogoutAsync(LogoutRequest request, CancellationToken ct = default)
    {
        var userId = _currentUserService.RequireUserId();
        _auditLog.Security("signout", "success", userId: userId);
        var tokens = new List<RefreshToken>();

        // The refresh token named in the body, but only if it belongs to the caller:
        // a signed-in user must not be able to end someone else's session.
        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            var tokenHash = _jwtTokenService.HashToken(request.RefreshToken);
            var named = await _dbContext.RefreshTokens
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.TokenHash == tokenHash && t.UserId == userId, ct);
            if (named is not null)
                tokens.Add(named);
        }

        // The session the access token itself belongs to, so logout works even when the
        // client lost its refresh token, and the access token stops working immediately.
        var sessionClaim = _httpContextAccessor.HttpContext?.User.FindFirst(SessionClaimNames.SessionId)?.Value;
        if (Guid.TryParse(sessionClaim, out var sessionId) && tokens.All(t => t.Id != sessionId))
        {
            var current = await _dbContext.RefreshTokens
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.Id == sessionId && t.UserId == userId, ct);
            if (current is not null)
                tokens.Add(current);
        }

        if (tokens.Count == 0)
            return;

        foreach (var token in tokens)
        {
            if (!token.IsRevoked)
                token.Revoke(RefreshTokenRevokeReasons.LoggedOut);

            if (!string.IsNullOrEmpty(request.DeviceToken) && token.DeviceToken == request.DeviceToken)
                token.DeviceToken = null; // Unregister push token
        }

        await _dbContext.SaveChangesAsync(ct);
    }

    public async Task<object> GetCurrentUserProfileAsync(CancellationToken ct = default)
    {
        var userId = _currentUserService.RequireUserId();

        var user = await UsersWithPermissions()
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException(ErrorMessages.UserNotFound);

        if (!user.IsActive)
            throw new ForbiddenException(ErrorMessages.UserDeactivated);

        var permissions = (await EffectivePermissionsFor(user, ct))
            .OrderBy(name => name)
            .ToList();

        // The profile is the caller's own data and travels over the authenticated
        // connection. Encrypting it with a key that ships inside every client added no
        // protection, so it is plain by default. Older app builds that can only read the
        // encrypted form can be served by turning ResponseEncryption:LegacyEncryptedProfile
        // on until they are updated.
        if (!_configuration.GetValue<bool>("ResponseEncryption:LegacyEncryptedProfile"))
        {
            return new StaffProfileDto
            {
                Id = user.Id.ToString(),
                FullName = user.FullName,
                Role = user.RoleEntity?.Name ?? user.Role.ToString(),
                Permissions = permissions
            };
        }

        return new EncryptedStaffProfileDto
        {
            Id = Encrypt(user.Id.ToString()),
            FullName = Encrypt(user.FullName),
            Role = Encrypt(user.RoleEntity?.Name ?? user.Role.ToString()),
            Permissions = Encrypt(System.Text.Json.JsonSerializer.Serialize(permissions))
        };
    }

    public async Task<MyProfileResponse> GetMyProfileAsync(CancellationToken ct = default)
    {
        var userId = _currentUserService.RequireUserId();

        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(u => u.RoleEntity)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException(ErrorMessages.UserNotFound);

        if (!user.IsActive)
            throw new ForbiddenException(ErrorMessages.UserDeactivated);

        return MapProfile(user);
    }

    public async Task<MyProfileResponse> UpdateMyProfileAsync(UpdateMyProfileRequest request, CancellationToken ct = default)
    {
        var userId = _currentUserService.RequireUserId();

        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .Include(u => u.RoleEntity)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException(ErrorMessages.UserNotFound);

        if (!user.IsActive)
            throw new ForbiddenException(ErrorMessages.UserDeactivated);

        if (!string.IsNullOrWhiteSpace(request.FullName))
            user.FullName = request.FullName.Trim();

        var usernameChange = false;
        if (!string.IsNullOrWhiteSpace(request.Username))
        {
            var username = request.Username.Trim().ToLowerInvariant();
            if (username != user.Username)
            {
                if (await _dbContext.Users.IgnoreQueryFilters()
                        .AnyAsync(u => u.Username == username && u.Id != userId, ct))
                    throw new ConflictException("That username is already taken.");
                usernameChange = true;
            }
        }

        if (request.Phone is not null)
        {
            var phone = request.Phone.Trim();
            user.Phone = phone.Length == 0 ? null : phone;
        }

        var passwordChange = !string.IsNullOrWhiteSpace(request.NewPassword);
        var pinChange = !string.IsNullOrWhiteSpace(request.NewPin);
        if (pinChange && !Roles.CanUsePin(user.RoleEntity?.Name ?? user.Role.ToString()))
            throw new ValidationException("NewPin", "Owner and Manager accounts sign in with a password only.");
        var firstPin = pinChange && string.IsNullOrEmpty(user.PinHash);

        // A borrowed session must not be able to rename the account or plant a PIN.
        if (usernameChange || firstPin)
            VerifyCurrentCredential(user, request);

        if (usernameChange)
            user.Username = request.Username!.Trim().ToLowerInvariant();

        if (passwordChange)
        {
            if (string.IsNullOrEmpty(request.CurrentPassword))
                throw new ValidationException("CurrentPassword", "Enter your current password.");

            if (string.IsNullOrEmpty(user.PasswordHash) ||
                !CredentialHasher.Verify(request.CurrentPassword, user.PasswordHash))
                throw new ValidationException("CurrentPassword", "Your current password is incorrect.");

            if (request.NewPassword == request.CurrentPassword)
                throw new ValidationException("NewPassword", "Choose a password different from the current one.");

            user.PasswordHash = CredentialHasher.Hash(request.NewPassword!);
        }

        if (pinChange)
        {
            if (!firstPin)
            {
                if (string.IsNullOrEmpty(request.CurrentPin))
                    throw new ValidationException("CurrentPin", "Enter your current PIN.");

                if (!CredentialHasher.Verify(request.CurrentPin, user.PinHash))
                    throw new ValidationException("CurrentPin", "Your current PIN is incorrect.");

                if (request.NewPin == request.CurrentPin)
                    throw new ValidationException("NewPin", "Choose a PIN different from the current one.");
            }

            user.PinHash = CredentialHasher.Hash(request.NewPin!);
        }

        user.UpdatedAt = DateTime.UtcNow;
        if (usernameChange || passwordChange || pinChange)
            await _dbContext.RevokeActiveRefreshTokensAsync(user.Id, RefreshTokenRevokeReasons.CredentialsChanged, ct);
        await _dbContext.SaveChangesAsync(ct);

        return MapProfile(user);
    }

    private static void VerifyCurrentCredential(User user, UpdateMyProfileRequest request)
    {
        if (!string.IsNullOrEmpty(user.PasswordHash))
        {
            if (string.IsNullOrEmpty(request.CurrentPassword) ||
                !CredentialHasher.Verify(request.CurrentPassword, user.PasswordHash))
            {
                throw new ValidationException("CurrentPassword",
                    "Enter your current password to confirm this change.");
            }
            return;
        }

        if (!string.IsNullOrEmpty(user.PinHash))
        {
            if (string.IsNullOrEmpty(request.CurrentPin) ||
                !CredentialHasher.Verify(request.CurrentPin, user.PinHash))
            {
                throw new ValidationException("CurrentPin",
                    "Enter your current PIN to confirm this change.");
            }
            return;
        }

        throw new ForbiddenException(
            "Your account has no password or PIN set. Ask a manager to reset your credentials.");
    }

    /// <summary>The restaurant's own permissions for the user's role, or the platform defaults.</summary>
    private async Task<IReadOnlyCollection<string>> EffectivePermissionsFor(User user, CancellationToken ct) =>
        user.RoleId is { } roleId && (user.RoleEntity?.IsActive ?? true)
            ? await EffectivePermissions.ForRoleAsync(_dbContext, roleId, user.RestaurantId, ct)
            : Array.Empty<string>();

    /// <summary>
    /// Failed sign-ins are counted per username <i>and</i> client address, so someone guessing
    /// from one address locks only themselves out instead of the real user. A much higher
    /// account-wide limit still stops slow guessing spread over many addresses.
    /// </summary>
    private void EnsureNotLocked(string username)
    {
        if (_cache.TryGetValue(LockKey(username, ClientAddress()), out _) ||
            _cache.TryGetValue(AccountLockKey(username), out _))
            throw new ForbiddenException("Too many failed sign-in attempts. Try again in 15 minutes.");
    }

    private void RegisterFailure(string username)
    {
        var options = new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = LockoutWindow };
        var address = ClientAddress();

        var attempts = Increment(FailureKey(username, address), options);
        if (attempts >= MaxFailedAttempts)
        {
            _cache.Set(LockKey(username, address), true, options);
            _auditLog.Security("signin.lockout", "locked", username, detail: $"{attempts} failed attempts from {address}");
            _logger.LogWarning("Sign-in for {Username} from {Address} locked for 15 minutes after {Attempts} failed attempts.",
                username, address, attempts);
        }

        var accountAttempts = Increment(AccountFailureKey(username), options);
        if (accountAttempts >= MaxAccountFailedAttempts)
        {
            _cache.Set(AccountLockKey(username), true, options);
            _auditLog.Security("signin.lockout", "locked", username, detail: $"account locked after {accountAttempts} failed attempts from several addresses");
            _logger.LogWarning("Account {Username} locked for 15 minutes after {Attempts} failed sign-ins from several addresses.",
                username, accountAttempts);
        }
    }

    private void ClearFailures(string username) =>
        _cache.Remove(FailureKey(username, ClientAddress()));

    private int Increment(string key, MemoryCacheEntryOptions options)
    {
        var attempts = (_cache.TryGetValue(key, out int current) ? current : 0) + 1;
        _cache.Set(key, attempts, options);
        return attempts;
    }

    private string ClientAddress() =>
        _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static string FailureKey(string username, string address) => $"auth-fail:{username}:{address}";
    private static string LockKey(string username, string address) => $"auth-lock:{username}:{address}";
    private static string AccountFailureKey(string username) => $"auth-fail-account:{username}";
    private static string AccountLockKey(string username) => $"auth-lock-account:{username}";

    private static MyProfileResponse MapProfile(User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Username = user.Username,
        Phone = user.Phone,
        Role = user.RoleEntity?.Name ?? user.Role.ToString(),
        HasPin = !string.IsNullOrEmpty(user.PinHash)
    };

    private string Encrypt(string plainText)
    {
        var secret = _configuration["ResponseEncryption:Key"]?.Trim();
        if (string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException("ResponseEncryption:Key must be configured.");

        var key = SHA256.HashData(Encoding.UTF8.GetBytes(secret));
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plaintext = Encoding.UTF8.GetBytes(plainText);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        var payload = new byte[nonce.Length + ciphertext.Length + tag.Length];
        Buffer.BlockCopy(nonce, 0, payload, 0, nonce.Length);
        Buffer.BlockCopy(ciphertext, 0, payload, nonce.Length, ciphertext.Length);
        Buffer.BlockCopy(tag, 0, payload, nonce.Length + ciphertext.Length, tag.Length);
        return Convert.ToBase64String(payload);
    }

    /// <summary>
    /// Picks the branch the session will operate in. Managers are limited to their assigned
    /// branches; everyone else falls back to their home branch and then to the restaurant's
    /// oldest active branch. Owners can pick any active branch. Empty for the platform SuperAdmin.
    /// </summary>
    private async Task<Guid> ResolveActiveBranchAsync(User user, Guid? preferredBranchId, CancellationToken ct)
    {
        if (user.RestaurantId is not { } restaurantId)
        {
            if (preferredBranchId.HasValue || user.BranchId.HasValue)
                throw new ForbiddenException("Branch switching is not available for this account.");
            return Guid.Empty;
        }

        var restaurantActive = await _dbContext.Restaurants
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(r => r.Id == restaurantId && r.IsActive, ct);
        if (!restaurantActive)
            throw new ForbiddenException("This restaurant is not active.");

        var role = user.RoleEntity?.Name ?? user.Role.ToString();
        HashSet<Guid>? assignedBranches = null;
        if (string.Equals(role, Roles.Manager, StringComparison.OrdinalIgnoreCase))
        {
            assignedBranches = await AssignedBranchIdsAsync(user, ct);
            if (preferredBranchId is { } requested && !assignedBranches.Contains(requested))
                throw new ForbiddenException("This branch is not assigned to you.");
        }

        var branchId = preferredBranchId ?? user.BranchId;
        if (assignedBranches is not null && branchId is { } chosen && !assignedBranches.Contains(chosen))
            branchId = null; // The manager's home branch moved out of their assignment.

        if (branchId is null)
        {
            var activeBranches = await _dbContext.Branches
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(b => b.RestaurantId == restaurantId && b.IsActive)
                .OrderBy(b => b.CreatedAt)
                .Select(b => b.Id)
                .ToListAsync(ct);

            if (assignedBranches is not null)
            {
                var fallback = activeBranches.FirstOrDefault(assignedBranches.Contains);
                if (fallback == Guid.Empty)
                    throw new ForbiddenException("No branch is assigned to your account.");
                return fallback;
            }

            if (activeBranches.Count == 0)
                throw new ForbiddenException("This restaurant has no active branch.");
            return activeBranches[0];
        }

        var branchActive = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(b => b.Id == branchId && b.RestaurantId == restaurantId && b.IsActive, ct);
        if (!branchActive)
            throw new ForbiddenException("This branch is not active.");

        return branchId.Value;
    }

    /// <summary>Branches a manager may work in: the assigned branches plus the home branch.</summary>
    private async Task<HashSet<Guid>> AssignedBranchIdsAsync(User user, CancellationToken ct)
    {
        var ids = await _dbContext.UserBranches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ub => ub.UserId == user.Id)
            .Select(ub => ub.BranchId)
            .ToListAsync(ct);

        var assigned = ids.ToHashSet();
        if (user.BranchId is { } home)
            assigned.Add(home);
        return assigned;
    }

    /// <param name="sessionExpiresAt">Deadline of the session being continued (refresh, branch
    /// switch). Null for a new sign-in, which starts a new deadline.</param>
    private async Task<AuthResponse> GenerateAuthResponseAsync(
        User user,
        string? deviceToken,
        Guid activeBranchId,
        CancellationToken ct,
        DateTime? sessionExpiresAt = null)
    {
        var expiryMinutes = int.TryParse(_configuration["Jwt:ExpiryMinutes"], out var minutes) ? minutes : 15;
        var refreshExpiryDays = int.TryParse(_configuration["Jwt:RefreshTokenExpiryDays"], out var days) ? days : 7;
        var maxSessionHours = int.TryParse(_configuration["Jwt:MaxSessionHours"], out var hours) ? hours : 12;

        // A refresh token never outlives its session: at most Jwt:MaxSessionHours after the
        // original sign-in (0 = no limit beyond the refresh token lifetime).
        var now = DateTime.UtcNow;
        var refreshExpiresAt = now.AddDays(refreshExpiryDays);
        var deadline = sessionExpiresAt
            ?? (maxSessionHours > 0 ? now.AddHours(maxSessionHours) : refreshExpiresAt);
        if (deadline < refreshExpiresAt)
            refreshExpiresAt = deadline;

        // The refresh token's id doubles as the session id carried in the access token.
        var sessionId = Guid.NewGuid();
        var accessToken = _jwtTokenService.GenerateAccessToken(user, activeBranchId, sessionId,
            await EffectivePermissionsFor(user, ct));
        var rawRefreshToken = _jwtTokenService.GenerateRefreshToken();
        var hashedRefreshToken = _jwtTokenService.HashToken(rawRefreshToken);

        var refreshTokenEntity = new RefreshToken
        {
            Id = sessionId,
            UserId = user.Id,
            ActiveBranchId = activeBranchId == Guid.Empty ? null : activeBranchId,
            TokenHash = hashedRefreshToken,
            ExpiresAt = refreshExpiresAt,
            DeviceToken = deviceToken,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.RefreshTokens.Add(refreshTokenEntity);
        await _dbContext.SaveChangesAsync(ct);

        return new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = rawRefreshToken,
            AccessTokenExpiry = DateTime.UtcNow.AddMinutes(expiryMinutes),
            RestaurantId = user.RestaurantId,
            BranchId = activeBranchId == Guid.Empty ? null : activeBranchId
        };
    }
}
