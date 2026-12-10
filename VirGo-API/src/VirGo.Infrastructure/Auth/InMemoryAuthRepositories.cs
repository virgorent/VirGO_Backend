using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using VirGo.Application.Auth;
using VirGo.Application.Abstractions;
using VirGo.Domain.Auth;

namespace VirGo.Infrastructure.Auth;

public sealed class InMemoryUserRepository : IUserRepository
{
    private readonly ConcurrentDictionary<string, User> users = new(StringComparer.OrdinalIgnoreCase);

    // Borrado definitivo (spec 018): lo usa InMemoryAccountEraser.
    internal bool Remove(string userId)
    {
        var current = users.Values.FirstOrDefault(user => user.Id == userId);
        return current is not null && users.TryRemove(current.Email, out _);
    }

    public InMemoryUserRepository(
        IConfiguration configuration,
        IPasswordHasher passwordHasher,
        IClock clock)
    {
        var email = (configuration["Authentication:DemoEmail"] ?? "demo@virgo.mx").Trim().ToLowerInvariant();
        var now = clock.UtcNow;
        var user = new User
        {
            Id = "8f6b8b48-f5d0-4f65-8fb0-2a7f0f6ab4b1",
            Name = "VirGo Demo",
            Email = email,
            Phone = "+524420000000",
            PasswordHash = string.Empty,
            Role = UserRole.Client,
            IsVerified = false,
            FailedLoginCount = 0,
            UnreadNotices = 0,
            CreatedAt = now,
            UpdatedAt = now
        };
        user.PasswordHash = passwordHasher.Hash(
            user,
            configuration["Authentication:DemoPassword"] ?? "VirGo-local-only-password");
        users[email] = user;
    }

    public Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        users.TryGetValue(email, out var user);
        return Task.FromResult(user);
    }

    public Task<User?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(users.Values.FirstOrDefault(user => user.Id == id));
    }

    public Task AddAsync(User user, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!users.TryAdd(user.Email, user))
        {
            throw new DuplicateUserEmailException();
        }

        return Task.CompletedTask;
    }

    public Task UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        users[user.Email] = user;
        return Task.CompletedTask;
    }

    public Task<User?> RecordFailedLoginAsync(
        string userId,
        DateTime now,
        int lockoutThreshold,
        TimeSpan lockoutDuration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = users.Values.FirstOrDefault(candidate => candidate.Id == userId);
        if (user is null)
        {
            return Task.FromResult<User?>(null);
        }

        lock (user)
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= lockoutThreshold)
            {
                user.LockoutEndsAt = now.Add(lockoutDuration);
            }

            user.UpdatedAt = now;
        }

        return Task.FromResult<User?>(user);
    }

    public Task ResetLoginFailuresAsync(string userId, DateTime now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = users.Values.FirstOrDefault(candidate => candidate.Id == userId);
        if (user is not null)
        {
            lock (user)
            {
                user.FailedLoginCount = 0;
                user.LockoutEndsAt = null;
                user.UpdatedAt = now;
            }
        }

        return Task.CompletedTask;
    }

    public Task SetProviderIdAsync(string userId, string providerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var current = users.Values.FirstOrDefault(user => user.Id == userId);
        if (current is not null) current.ProviderId = providerId;
        return Task.CompletedTask;
    }

    public Task SetPasswordAsync(string userId, string passwordHash, DateTime now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = users.Values.FirstOrDefault(candidate => candidate.Id == userId);
        if (user is not null)
        {
            user.PasswordHash = passwordHash;
            user.UpdatedAt = now;
        }
        return Task.CompletedTask;
    }

    public Task<User?> UpdateProfileAsync(string userId, string name, string phone, DateTime now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = users.Values.FirstOrDefault(candidate => candidate.Id == userId);
        if (user is null) return Task.FromResult<User?>(null);
        var updated = new User
        {
            Id = user.Id,
            Name = name,
            Email = user.Email,
            Phone = phone,
            ProviderId = user.ProviderId,
            PasswordHash = user.PasswordHash,
            Role = user.Role,
            IsVerified = user.IsVerified,
            FailedLoginCount = user.FailedLoginCount,
            LockoutEndsAt = user.LockoutEndsAt,
            UnreadNotices = user.UnreadNotices,
            CreatedAt = user.CreatedAt,
            UpdatedAt = now
        };
        users[user.Email] = updated;
        return Task.FromResult<User?>(updated);
    }

    public Task<bool> SetVerifiedAsync(string userId, DateTime now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = users.Values.FirstOrDefault(candidate => candidate.Id == userId);
        if (user is null) return Task.FromResult(false);
        user.IsVerified = true;
        user.UpdatedAt = now;
        return Task.FromResult(true);
    }

    public Task SetMfaEnabledAsync(string userId, bool enabled, DateTime now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = users.Values.FirstOrDefault(candidate => candidate.Id == userId);
        if (user is not null)
        {
            user.MfaEnabled = enabled;
            user.UpdatedAt = now;
        }
        return Task.CompletedTask;
    }
}

public sealed class InMemoryPasswordResetRepository : IPasswordResetRepository
{
    private readonly object sync = new();
    private readonly Dictionary<string, PasswordReset> resets = new(StringComparer.Ordinal);

    internal void RemoveForUser(string userId)
    {
        lock (sync)
        {
            foreach (var key in resets.Where(pair => pair.Value.UserId == userId).Select(pair => pair.Key).ToArray()) resets.Remove(key);
        }
    }

    public Task ReplaceAsync(PasswordReset reset, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            foreach (var key in resets.Where(pair => pair.Value.UserId == reset.UserId).Select(pair => pair.Key).ToArray()) resets.Remove(key);
            resets[reset.Id] = reset;
        }
        return Task.CompletedTask;
    }

    public Task<PasswordReset?> FindAsync(string userId, string purpose, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync) return Task.FromResult(resets.Values.FirstOrDefault(reset => reset.UserId == userId && reset.Purpose == purpose));
    }

    public Task<bool> IncrementAttemptsAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            if (!resets.TryGetValue(id, out var reset) || reset.Attempts >= 5) return Task.FromResult(false);
            resets[id] = reset with { Attempts = reset.Attempts + 1 };
            return Task.FromResult(true);
        }
    }

    public Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync) resets.Remove(id);
        return Task.CompletedTask;
    }
}

public sealed class InMemorySessionRepository : ISessionRepository
{
    private readonly ConcurrentDictionary<string, Session> sessions = new(StringComparer.Ordinal);
    private readonly object gate = new();

    public Task<Session?> FindAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
            return Task.FromResult(
                sessions.TryGetValue(sessionId, out var session) && session.UserId == userId
                    ? session
                    : null);
    }

    public Task AddAsync(Session session, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (!sessions.TryAdd(session.Id, session))
                throw new InvalidOperationException("The session id already exists.");
        }

        return Task.CompletedTask;
    }

    public Task<Session?> RotateTokenAsync(
        string presentedTokenHash,
        string replacementTokenHash,
        DateTime now,
        DateTime expiresAt,
        DateTime purgeAt,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var session = sessions.Values.FirstOrDefault(candidate =>
                candidate.TokenHash == presentedTokenHash || candidate.UsedTokenHashes.Contains(presentedTokenHash, StringComparer.Ordinal));
            if (session is null) return Task.FromResult<Session?>(null);

            if (session.UsedTokenHashes.Contains(presentedTokenHash, StringComparer.Ordinal))
            {
                sessions.TryRemove(session.Id, out _);
                return Task.FromResult<Session?>(null);
            }
            if (session.IsExpired(now)) return Task.FromResult<Session?>(null);

            var rotated = new Session
            {
                Id = session.Id,
                UserId = session.UserId,
                TokenHash = replacementTokenHash,
                UsedTokenHashes = [.. session.UsedTokenHashes, presentedTokenHash],
                CreatedAt = session.CreatedAt,
                ExpiresAt = expiresAt,
                PurgeAt = purgeAt
            };
            sessions[session.Id] = rotated;
            return Task.FromResult<Session?>(rotated);
        }
    }

    public Task<bool> DeleteAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (!sessions.TryGetValue(sessionId, out var session) || session.UserId != userId)
                return Task.FromResult(false);
            return Task.FromResult(sessions.TryRemove(sessionId, out _));
        }
    }

    public Task DeleteAllAsync(string userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            foreach (var session in sessions.Values.Where(session => session.UserId == userId))
                sessions.TryRemove(session.Id, out _);
        }

        return Task.CompletedTask;
    }
}
