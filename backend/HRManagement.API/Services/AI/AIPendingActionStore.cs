using System.Collections.Concurrent;
using System.Security.Cryptography;
using HRManagement.API.Configuration;
using HRManagement.API.DTOs;

namespace HRManagement.API.Services.AI;

/// <summary>A data change prepared by the assistant, waiting for the user's confirmation.</summary>
public sealed record PendingAIAction(
    string Id,
    int UserId,
    Guid ConversationId,
    long MessageId,
    string Kind,
    CreateAttendanceRequest Attendance,
    AIActionDto Card,
    DateTimeOffset ExpiresAt);

/// <summary>
/// In-memory store of pending confirmations (singleton). Entries are tied to the user who asked, expire after
/// 15 minutes and can be used once. A restart of the API discards them: nothing is saved without a confirmation.
/// </summary>
public sealed class AIPendingActionStore
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private readonly ConcurrentDictionary<string, PendingAIAction> _items = new();

    public static string NewId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    public void Add(PendingAIAction action)
    {
        RemoveExpired();
        _items[action.Id] = action;
    }

    /// <summary>Removes and returns the action if it belongs to the user; null if unknown, used, expired or someone else's.</summary>
    public PendingAIAction? Take(string id, int userId)
    {
        RemoveExpired();
        if (!_items.TryGetValue(id, out var action) || action.UserId != userId) return null;
        return _items.TryRemove(id, out var taken) ? taken : null;
    }

    private void RemoveExpired()
    {
        var now = SriLankaTime.Now;
        foreach (var (key, value) in _items)
            if (value.ExpiresAt <= now) _items.TryRemove(key, out _);
    }
}
