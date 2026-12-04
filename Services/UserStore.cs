using System.Collections.Concurrent;
using TotpLoginMvc.Models;

namespace TotpLoginMvc.Services;

/// <summary>
/// 示範用的記憶體會員資料庫，伺服器重開資料就會消失。
/// 正式環境請改成 EF Core 等真正的資料庫。
/// </summary>
public class UserStore
{
    private readonly ConcurrentDictionary<string, AppUser> _users =
        new(StringComparer.OrdinalIgnoreCase);

    public bool TryAdd(AppUser user) => _users.TryAdd(user.Username, user);

    public AppUser? Find(string? username) =>
        username != null && _users.TryGetValue(username, out var u) ? u : null;
}
