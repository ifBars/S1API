using System;
using System.Collections.Generic;
#if IL2CPPMELON
using System.Linq;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
#else
using System.Runtime.CompilerServices;
#endif

namespace S1API.Internal.Abstraction
{
    /// <summary>
    /// INTERNAL: Remembers, for each event object, which listeners were added and the exact delegate the event got.
    /// On IL2CPP every conversion from a managed delegate makes a new native one, and an event only removes the one that
    /// was added. A record is keyed by listener and event name; the name is null when the object is the event itself.
    /// </summary>
    internal static class EventSubscriptions
    {
#if IL2CPPMELON
        // Wrappers are recreated for the same native object, so records are keyed by native address. The weak handle
        // tells a live object from a new one that reuses the address of a collected one.
        private static readonly Dictionary<IntPtr, (nint Handle, Dictionary<(Delegate, string?), object> Listeners)> Records =
            new Dictionary<IntPtr, (nint, Dictionary<(Delegate, string?), object>)>();

        internal static Dictionary<(Delegate, string?), object>? For(object eventOwner, bool create)
        {
            IntPtr pointer = ((Il2CppObjectBase)eventOwner).Pointer;
            if (Records.TryGetValue(pointer, out var record))
            {
                if (IL2CPP.il2cpp_gchandle_get_target(record.Handle) == pointer)
                    return record.Listeners;

                Forget(pointer, record.Handle);
            }

            if (!create)
                return null;

            var listeners = new Dictionary<(Delegate, string?), object>();
            Records.Add(pointer, (IL2CPP.il2cpp_gchandle_new_weakref(pointer, false), listeners));
            return listeners;
        }

        internal static void Sweep()
        {
            foreach (var pair in Records.ToArray())
            {
                if (IL2CPP.il2cpp_gchandle_get_target(pair.Value.Handle) != pair.Key)
                    Forget(pair.Key, pair.Value.Handle);
            }
        }

        private static void Forget(IntPtr pointer, nint handle)
        {
            IL2CPP.il2cpp_gchandle_free(handle);
            Records.Remove(pointer);
        }
#else
        private static readonly ConditionalWeakTable<object, Dictionary<(Delegate, string?), object>> Records =
            new ConditionalWeakTable<object, Dictionary<(Delegate, string?), object>>();

        internal static Dictionary<(Delegate, string?), object>? For(object eventOwner, bool create)
        {
            if (create)
                return Records.GetOrCreateValue(eventOwner);
            return Records.TryGetValue(eventOwner, out var listeners) ? listeners : null;
        }

        /// <summary>Nothing to do: the weak table drops the records of collected objects itself.</summary>
        internal static void Sweep()
        {
        }
#endif
    }
}
