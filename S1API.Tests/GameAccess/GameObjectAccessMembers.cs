using System.Reflection;
using S1API.GameAccess;

namespace S1API.Tests.GameAccess;

/// <summary>
/// Identifies the opt-in members that hand a wrapper's game object to a mod.
/// </summary>
/// <remarks>
/// Surface tests that keep game types off a wrapper's public API skip exactly the members marked with
/// <see cref="DirectGameAccessAttribute"/>. Their shape is frozen by <see cref="GameObjectAccessContractTests"/>
/// instead.
/// </remarks>
internal static class GameObjectAccessMembers
{
    public static bool IsDirectGameAccess(MemberInfo member) =>
        member.IsDefined(typeof(DirectGameAccessAttribute), inherit: false);
}
