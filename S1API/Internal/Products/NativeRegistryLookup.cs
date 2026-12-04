#if IL2CPPMELON
using Il2CppInterop.Runtime.InteropTypes;
using S1Registry = Il2CppScheduleOne.Registry;
#elif MONOMELON
using S1Registry = ScheduleOne.Registry;
#endif

using S1API.Internal.Utils;

namespace S1API.Internal.Products
{
    /// <summary>
    /// INTERNAL: Resolves native registry items as a derived definition type on both runtimes.
    /// </summary>
    /// <remarks>
    /// <c>Registry.GetItem</c> returns an <c>ItemDefinition</c>. On IL2CPP the managed wrapper is
    /// only of the derived type when an earlier caller already created one for the same native
    /// object, so a managed <c>as</c> cast returns null for vanilla items such as <c>cocaine</c>.
    /// </remarks>
    internal static class NativeRegistryLookup
    {
        internal static bool TryGet<T>(string? id, out T result)
#if IL2CPPMELON
            where T : Il2CppObjectBase
#elif MONOMELON
            where T : class
#endif
        {
            result = null!;
            if (string.IsNullOrEmpty(id))
                return false;

            object? item = S1Registry.GetItem(id);
            return item != null && CrossType.Is(item, out result);
        }
    }
}
