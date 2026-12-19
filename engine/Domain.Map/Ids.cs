using System;

namespace Domain.Map;

/// <summary>
/// Permanent unique ids for things in play (tokens now; maps, effects and others later). An id never changes
/// and is never reused, so other records (and later other machines) can point at the thing safely. Show
/// names to people, never ids.
/// </summary>
public static class Ids
{
    /// <summary>A new id such as "token-3f2a9c...": the kind, a dash, and 32 hex digits.</summary>
    public static string New(string kind) => $"{kind}-{Guid.NewGuid():N}";
}
