using System.Reflection;

namespace S1API.Tests.GameAccess;

/// <summary>
/// Identifies the opt-in members that hand a wrapper's game object to a mod.
/// </summary>
/// <remarks>
/// Surface tests that keep game types off a wrapper's public API skip exactly these members. Their shape is frozen
/// by <see cref="GameObjectAccessContractTests"/> instead.
/// </remarks>
internal static class GameObjectAccessMembers
{
    public static bool IsToS1(MemberInfo member) =>
        member is MethodInfo method
        && method.Name == "ToS1"
        && !method.IsStatic
        && method.IsPublic
        && !method.IsVirtual
        && method.GetParameters().Length == 0;
}
