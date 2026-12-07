#if IL2CPPMELON
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using S1API.Logging;

namespace S1API.Internal.Utils
{
    /// <summary>
    /// Tells whether the <c>this</c> of a patched IL2CPP method is really an object of the patched class.
    /// </summary>
    /// <remarks>
    /// IL2CPP folds methods with identical compiled bodies into one native function, and a Harmony patch detours that
    /// function, so the patch also runs for every other method folded into it. Where one of those belongs to a
    /// struct, the trampoline hands the patch a pointer into the struct as <c>this</c>: its first word is data, not
    /// a class, and any member access on the wrapper takes the process down. The check reads the first word of the
    /// object (its native class) and only passes it to the runtime when it is a class of the patched class's own
    /// assembly, so the runtime is never called with a value that is not a class.
    /// </remarks>
    internal static class FoldedCodeGuard
    {
        /// <summary>The patched class and every class of its assembly that derives from it; never changed once built.</summary>
        private sealed class ClassSet
        {
            internal IntPtr Wanted;
            internal HashSet<IntPtr> Accepted = new HashSet<IntPtr>();
        }

        private static readonly Log Logger = new Log("FoldedCodeGuard");
        private static readonly object Gate = new object();
        private static readonly Dictionary<Type, ClassSet> Sets = new Dictionary<Type, ClassSet>();
        private static readonly HashSet<string> Reported = new HashSet<string>();

        /// <summary>
        /// Returns <see langword="true"/> when <paramref name="instance"/> is an object of <typeparamref name="T"/>
        /// or a subclass, and <see langword="false"/> when its first word is no such class.
        /// </summary>
        /// <typeparam name="T">The IL2CPP type the patch is written for.</typeparam>
        /// <param name="instance">The <c>__instance</c> handed to the patch.</param>
        /// <returns>
        /// <see langword="false"/> when the call came through shared code from another class or a struct, and the
        /// patch must not touch the instance. When the class cannot be read, <see langword="true"/>, so the patch
        /// runs as it would without the guard.
        /// </returns>
        internal static bool IsInstanceOf<T>(Il2CppObjectBase? instance) where T : Il2CppObjectBase
        {
            if (instance == null)
                return false;

            try
            {
                IntPtr pointer = instance.Pointer;
                if (pointer == IntPtr.Zero)
                    return false;

                ClassSet set = GetSet<T>();
                IntPtr actual = Marshal.ReadIntPtr(pointer);
                if (actual == set.Wanted || set.Accepted.Contains(actual))
                    return true;

                ReportOnce(
                    "foreign:" + typeof(T).FullName,
                    "A patched " + typeof(T).Name + " method was called on an object that is not one "
                    + "(shared native code with another class or a struct); the patch stands down for it.");
                return false;
            }
            catch (Exception ex)
            {
                ReportOnce(
                    "read:" + typeof(T).FullName,
                    "Could not read the class of a patched " + typeof(T).Name + " call ("
                    + ex.GetType().Name + ": " + ex.Message + "); the patch runs unguarded for it.");
                return true;
            }
        }

        private static ClassSet GetSet<T>() where T : Il2CppObjectBase
        {
            lock (Gate)
            {
                if (Sets.TryGetValue(typeof(T), out ClassSet? existing))
                    return existing;

                var set = new ClassSet { Wanted = Il2CppClassPointerStore<T>.NativeClassPtr };
                IntPtr image = IL2CPP.il2cpp_class_get_image(set.Wanted);
                uint count = IL2CPP.il2cpp_image_get_class_count(image);
                for (uint i = 0; i < count; i++)
                {
                    IntPtr klass = IL2CPP.il2cpp_image_get_class(image, i);
                    if (klass != IntPtr.Zero && IL2CPP.il2cpp_class_is_assignable_from(set.Wanted, klass))
                        set.Accepted.Add(klass);
                }

                Sets[typeof(T)] = set;
                Logger.Msg(
                    $"Guarding patches on {typeof(T).Name}: {set.Accepted.Count} native classes derive from it.");
                return set;
            }
        }

        private static void ReportOnce(string key, string message)
        {
            lock (Gate)
            {
                if (!Reported.Add(key))
                    return;
            }

            Logger.Warning(message);
        }
    }
}
#endif
