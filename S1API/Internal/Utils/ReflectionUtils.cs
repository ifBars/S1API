using S1API.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace S1API.Internal.Utils
{
    /// <summary>
    /// INTERNAL: Provides generic reflection based methods for easier API development
    /// </summary>
    internal static class ReflectionUtils
    {
        private static readonly Log Logger = new Log("ReflectionUtils");

        private const BindingFlags InstanceMemberFlags = BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.Instance
            | BindingFlags.DeclaredOnly;

        private const BindingFlags StaticMemberFlags = BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.Static
            | BindingFlags.DeclaredOnly;

        /// <summary>
        /// Identifies all classes derived from another class.
        /// </summary>
        /// <typeparam name="TBaseClass">The base class derived from.</typeparam>
        /// <returns>A list of all types derived from the base class.</returns>
        internal static List<Type> GetDerivedClasses<TBaseClass>()
        {
            Type baseType = typeof(TBaseClass);
            ScanPlan? plan;
            long generation;
            lock (DerivedClassCacheLock)
            {
                DerivedClassCache.TryGetValue(baseType, out plan);
                generation = _assemblyGeneration;
            }

            if (plan == null)
            {
                plan = BuildScanPlan(baseType);
                lock (DerivedClassCacheLock)
                {
                    // Not stored if an assembly loaded while scanning.
                    if (generation == _assemblyGeneration)
                        DerivedClassCache[baseType] = plan;
                }
            }

            // A fresh list every call: some callers sort or modify the result.
            var derivedClasses = new List<Type>();
            IReadOnlyDictionary<string, Assembly[]>? index = null;
            foreach (ScanPlanEntry entry in plan.Entries)
            {
                if (entry.Types != null)
                {
                    derivedClasses.AddRange(entry.Types);
                }
                else if (CanContainTypesDerivedFrom(entry.Assembly, baseType.Assembly.GetName(),
                             index ??= IndexAssembliesBySimpleName(AppDomain.CurrentDomain.GetAssemblies())))
                {
                    AddDerivedTypes(baseType, entry.Assembly, derivedClasses);
                }
            }
            return derivedClasses;
        }

        // Ordinary assemblies' results are kept until another assembly loads. Dynamic assemblies (every modded game
        // has some) can gain types without an AssemblyLoad event, so they are re-scanned on every call.
        private sealed class ScanPlanEntry
        {
            internal Assembly Assembly = null!;
            internal Type[]? Types;   // null: dynamic, scanned per call
        }

        private sealed class ScanPlan
        {
            internal ScanPlanEntry[] Entries = Array.Empty<ScanPlanEntry>();
        }

        private static readonly object DerivedClassCacheLock = new object();
        private static readonly Dictionary<Type, ScanPlan> DerivedClassCache = new Dictionary<Type, ScanPlan>();
        private static long _assemblyGeneration;

        static ReflectionUtils()
        {
            AppDomain.CurrentDomain.AssemblyLoad += (_, _) => InvalidateDerivedClassCache();
        }

        internal static void InvalidateDerivedClassCache()
        {
            lock (DerivedClassCacheLock)
            {
                _assemblyGeneration++;
                DerivedClassCache.Clear();
            }
        }

        private static ScanPlan BuildScanPlan(Type baseType)
        {
            Assembly baseAssembly = baseType.Assembly;
            Assembly[] loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies();
            IReadOnlyDictionary<string, Assembly[]> assembliesBySimpleName =
                IndexAssembliesBySimpleName(loadedAssemblies);
            var entries = new List<ScanPlanEntry>();
            int scanned = 0;
            foreach (Assembly assembly in loadedAssemblies)
            {
                if (assembly != baseAssembly && ShouldSkipAssembly(assembly))
                    continue;
                if (assembly.IsDynamic)
                {
                    // Kept even if it can't contain derived types yet; eligibility is re-checked per call.
                    entries.Add(new ScanPlanEntry { Assembly = assembly });
                    continue;
                }
                if (!CanContainTypesDerivedFrom(assembly, baseAssembly.GetName(), assembliesBySimpleName))
                    continue;
                var types = new List<Type>();
                AddDerivedTypes(baseType, assembly, types);
                entries.Add(new ScanPlanEntry { Assembly = assembly, Types = types.ToArray() });
                scanned++;
            }

            Logger.Debug(
                $"[S1API][Reflection] Scanned {scanned} of {loadedAssemblies.Length} loaded assemblies for types " +
                $"derived from '{baseType.FullName}'.");
            return new ScanPlan { Entries = entries.ToArray() };
        }

        private static void AddDerivedTypes(Type baseType, Assembly assembly, List<Type> derivedClasses)
        {
            foreach (Type type in SafeGetTypes(assembly))
            {
                try
                {
                    if (type == null)
                        continue;
                    if (baseType.IsAssignableFrom(type)
                        && type != baseType
                        && !type.IsAbstract)
                    {
                        derivedClasses.Add(type);
                    }
                }
                catch (TypeLoadException)
                {
                    // Ideally, we'd log this, but can be noisy and we've got no logger elsewhere
                }
                catch (Exception)
                {
                    // Catch-all for anything else (e.g., MissingMethodException)
                }
            }
        }

        internal static bool CanContainTypesDerivedFrom(
            Assembly candidateAssembly,
            Assembly baseAssembly,
            IEnumerable<Assembly> loadedAssemblies)
        {
            if (candidateAssembly == baseAssembly)
                return true;

            IReadOnlyDictionary<string, Assembly[]> assembliesBySimpleName =
                IndexAssembliesBySimpleName(loadedAssemblies);

            return ReferencesAssemblyTransitively(
                candidateAssembly,
                baseAssembly.GetName(),
                assembliesBySimpleName,
                new HashSet<Assembly>());
        }

        private static IReadOnlyDictionary<string, Assembly[]> IndexAssembliesBySimpleName(
            IEnumerable<Assembly> loadedAssemblies)
        {
            return loadedAssemblies
                .Where(assembly => assembly != null)
                .GroupBy(assembly => assembly.GetName().Name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.OrdinalIgnoreCase);
        }

        private static bool CanContainTypesDerivedFrom(
            Assembly candidateAssembly,
            AssemblyName baseAssemblyName,
            IReadOnlyDictionary<string, Assembly[]> assembliesBySimpleName)
        {
            if (AssemblyIdentityMatches(candidateAssembly.GetName(), baseAssemblyName))
                return true;

            return ReferencesAssemblyTransitively(
                candidateAssembly,
                baseAssemblyName,
                assembliesBySimpleName,
                new HashSet<Assembly>());
        }

        private static bool ReferencesAssemblyTransitively(
            Assembly candidateAssembly,
            AssemblyName baseAssemblyName,
            IReadOnlyDictionary<string, Assembly[]> assembliesBySimpleName,
            HashSet<Assembly> visitedAssemblies)
        {
            if (!visitedAssemblies.Add(candidateAssembly))
                return false;

            AssemblyName[] referencedAssemblies;
            try
            {
                referencedAssemblies = candidateAssembly.GetReferencedAssemblies();
            }
            catch
            {
                return false;
            }

            foreach (AssemblyName referencedAssembly in referencedAssemblies)
            {
                if (ReferenceBindsToDefinition(referencedAssembly, baseAssemblyName))
                    return true;

                string referencedName = referencedAssembly.Name ?? string.Empty;
                if (!assembliesBySimpleName.TryGetValue(referencedName, out Assembly[]? loadedReferences)
                    || loadedReferences == null)
                    continue;

                foreach (Assembly loadedReference in loadedReferences)
                {
                    if (!ShouldFollowLoadedReference(
                            loadedReference.GetName(),
                            referencedAssembly,
                            loadedReferences.Length))
                        continue;

                    if (ReferencesAssemblyTransitively(
                            loadedReference,
                            baseAssemblyName,
                            assembliesBySimpleName,
                            visitedAssemblies))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// INTERNAL: Does this reference bind to that assembly? The simple name and public key token must match; the
        /// version need not, because the runtime binds a reference to whichever assembly of that name is loaded. A mod
        /// built against an older S1API still runs against the loaded one, so it must still be scanned for the types
        /// that derive from it.
        /// </summary>
        internal static bool ReferenceBindsToDefinition(
            AssemblyName referenceAssemblyName,
            AssemblyName definitionAssemblyName)
        {
            if (!string.Equals(
                    referenceAssemblyName.Name,
                    definitionAssemblyName.Name,
                    StringComparison.OrdinalIgnoreCase))
                return false;

            byte[] referenceToken = referenceAssemblyName.GetPublicKeyToken() ?? Array.Empty<byte>();
            byte[] definitionToken = definitionAssemblyName.GetPublicKeyToken() ?? Array.Empty<byte>();
            return referenceToken.SequenceEqual(definitionToken);
        }

        /// <summary>
        /// INTERNAL: Should the scan follow a reference into this loaded assembly? An exact identity always; a different
        /// version only when it is the one assembly of that name loaded, since then the reference can only bind to it.
        /// With several same-named assemblies loaded it is unknown which one the reference means, so only an exact
        /// match is followed.
        /// </summary>
        internal static bool ShouldFollowLoadedReference(
            AssemblyName loadedAssemblyName,
            AssemblyName referenceAssemblyName,
            int loadedAssembliesWithThatName)
        {
            if (AssemblyIdentityMatches(loadedAssemblyName, referenceAssemblyName))
                return true;

            return loadedAssembliesWithThatName == 1
                   && ReferenceBindsToDefinition(referenceAssemblyName, loadedAssemblyName);
        }

        private static bool AssemblyIdentityMatches(
            AssemblyName referenceAssemblyName,
            AssemblyName definitionAssemblyName) =>
            string.Equals(
                referenceAssemblyName.FullName,
                definitionAssemblyName.FullName,
                StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// INTERNAL: Gets all types by their name.
        /// </summary>
        /// <param name="typeName">The name of the type.</param>
        /// <returns>The actual type identified by the name.</returns>
        internal static Type? GetTypeByName(string typeName)
        {
            // Fast path: allow fully-qualified type names to resolve quickly
            try
            {
                var direct = Type.GetType(typeName, throwOnError: false, ignoreCase: false);
                if (direct != null)
                    return direct;
            }
            catch { /* ignore */ }

            // First search through likely candidate assemblies (skip core/system ones)
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (Assembly assembly in assemblies.Where(a => !ShouldSkipAssembly(a)))
            {
                foreach (Type type in SafeGetTypes(assembly))
                {
                    if (type == null)
                        continue;

                    if (type.Name == typeName || type.FullName == typeName)
                        return type;
                }
            }

            // Fallback: search all assemblies but still use SafeGetTypes
            foreach (Assembly assembly in assemblies)
            {
                foreach (Type type in SafeGetTypes(assembly))
                {
                    if (type == null)
                        continue;

                    if (type.Name == typeName || type.FullName == typeName || (type.FullName != null && type.FullName.EndsWith("." + typeName)))
                        return type;
                }
            }

            return null;
        }
        
        /// <summary>
        /// INTERNAL: Determines whether to skip an assembly during reflection searches. Will skip assemblies that are unlikely to contain mod/game types.
        /// </summary>
        /// <param name="assembly">The assembly to check.</param>
        /// <returns>Whether to skip the assembly or not.</returns>
        private static bool ShouldSkipAssembly(Assembly assembly)
        {
            string? fullName = assembly.FullName;
            if (string.IsNullOrEmpty(fullName))
                return false;

            string assemblyName = assembly.GetName().Name ?? string.Empty;

            return fullName.StartsWith("System")
                   || fullName.StartsWith("Unity")
                   || fullName.StartsWith("Il2Cpp")
                   || assemblyName.StartsWith("Unity")
                   || assemblyName.StartsWith("Il2Cpp")
                   || assemblyName.StartsWith("Assembly-CSharp")
                   || fullName.StartsWith("mscorlib")
                   || fullName.StartsWith("Mono.")
                   || fullName.StartsWith("netstandard")
                   || fullName.StartsWith("com.rlabrecque")
                   || fullName.StartsWith("__Generated");
        }
        
        /// <summary>
        /// INTERNAL: Safely gets types from an assembly, even if some types fail to load.
        /// </summary>
        /// <param name="asm">The assembly to get types from.</param>
        /// <returns>The types that were successfully loaded from the assembly.</returns>
        private static IEnumerable<Type> SafeGetTypes(Assembly asm)
        {
            string assemblyName = asm.FullName ?? asm.GetName().Name ?? "<unknown>";
            Logger.Debug($"[S1API][Reflection] About to enumerate types in '{assemblyName}'.");

            try
            {
                Type[] types = asm.GetTypes();
                Logger.Debug(
                    $"[S1API][Reflection] Enumerated {types.Length} types in '{assemblyName}'.");
                return types;
            }
            catch (ReflectionTypeLoadException ex)
            {
                Type[] loadedTypes = ex.Types.Where(type => type != null).Cast<Type>().ToArray();
                Logger.Debug(
                    $"[S1API][Reflection] Partially enumerated {loadedTypes.Length} types in '{assemblyName}'.");
                return loadedTypes;
            }
            catch
            {
                Logger.Debug($"[S1API][Reflection] Failed to enumerate types in '{assemblyName}'.");
                return Array.Empty<Type>();
            }
        }

        /// <summary>
        /// INTERNAL: Recursively gets fields from a class down to the object type.
        /// </summary>
        /// <remarks>
        /// Each type in the chain is read with <see cref="BindingFlags.DeclaredOnly"/>, so private base-class
        /// fields are included and inherited public or protected fields are returned once, by their declaring type.
        /// </remarks>
        /// <param name="type">The type you want to recursively search.</param>
        /// <param name="bindingFlags">The binding flags to apply during the search.</param>
        /// <returns>Every matching field in the hierarchy, most-derived type first.</returns>
        internal static FieldInfo[] GetAllFields(Type? type, BindingFlags bindingFlags)
        {
            List<FieldInfo> fieldInfos = new List<FieldInfo>();
            while (type != null && type != typeof(object))
            {
                fieldInfos.AddRange(type.GetFields(bindingFlags | BindingFlags.DeclaredOnly));
                type = type.BaseType;
            }
            return fieldInfos.ToArray();
        }

        /// <summary>
        /// Recursively searches for a method by name from a class down to the object type.
        /// </summary>
        /// <param name="type">The type you want to recursively search.</param>
        /// <param name="methodName">The name of the method you're searching for.</param>
        /// <param name="bindingFlags">The binding flags to apply during the search.</param>
        /// <returns>The method info if found, otherwise null.</returns>
        internal static MethodInfo? GetMethod(Type? type, string methodName, BindingFlags bindingFlags)
        {
            while (type != null && type != typeof(object))
            {
                MethodInfo? method = type.GetMethod(methodName, bindingFlags);
                if (method != null)
                    return method;

                type = type.BaseType;
            }

            return null;
        }

        /// <summary>
        /// INTERNAL: The different ValueTuple types.
        /// </summary>
        private static readonly HashSet<Type> ValueTupleTypes = new HashSet<Type>()
        {
            typeof(ValueTuple<>),
            typeof(ValueTuple<,>),
            typeof(ValueTuple<,,>),
            typeof(ValueTuple<,,,>),
            typeof(ValueTuple<,,,,>),
            typeof(ValueTuple<,,,,,>),
            typeof(ValueTuple<,,,,,,>),
            typeof(ValueTuple<,,,,,,,>)
        };

        /// <summary>
        /// Checks whether the object is a ValueTuple
        /// </summary>
        /// <param name="obj">The object type to check</param>
        /// <returns>Whether the type is a ValueTuple or not</returns>
        internal static bool IsValueTuple(this object obj)
        {
            if (obj == null)
                return false;

            var type = obj.GetType();
            if (!type.IsValueType || !type.IsGenericType)
                return false;

            var genericType = type.GetGenericTypeDefinition();
            return ValueTupleTypes.Contains(genericType);
        }

        /// <summary>
        /// Retrieves the Items from the ValueTuple instance.
        /// </summary>
        /// <param name="obj">The ValueTuple instance</param>
        /// <returns>The items in the ValueTuple instance.</returns>
        internal static object?[]? GetValueTupleItems(this object obj)
        {
            if (!obj.IsValueTuple())
                return null;

            var fields = GetAllFields(obj.GetType(), BindingFlags.Instance | BindingFlags.Public);
            if (fields == null || fields.Length == 0)
                return null;

            return fields.Select(f => f.GetValue(obj))
                .ToArray();
        }

        /// <summary>
        /// INTERNAL: Shared cache for const string field retrieval across appearance classes.
        /// </summary>
        private static readonly Dictionary<Type, List<string>> ConstStringFieldsCache = new Dictionary<Type, List<string>>();

        /// <summary>
        /// INTERNAL: Retrieves and caches all public <c>const string</c> fields defined in the specified type.
        /// Shared implementation used by appearance classes to avoid code duplication.
        /// </summary>
        /// <param name="type">The type from which to retrieve constant string fields.</param>
        /// <returns>
        /// A list of constant string values defined in the type.
        /// </returns>
        /// <remarks>
        /// Uses reflection to gather constants and caches them for future calls to improve performance.
        /// </remarks>
        internal static List<string> GetConstStringFields(Type type)
        {
            if (ConstStringFieldsCache.TryGetValue(type, out var cached))
                return cached;

            var consts = new List<string>();
            var fields = type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
            foreach (var field in fields)
            {
                if (field is not { IsLiteral: true, IsInitOnly: false }
                    || field.FieldType != typeof(string)
                    || field.IsDefined(typeof(ObsoleteAttribute), inherit: false))
                    continue;

                string? value = field.GetRawConstantValue() as string;
                if (!string.IsNullOrWhiteSpace(value))
                    consts.Add(value);
            }

            ConstStringFieldsCache[type] = consts;
            return consts;
        }

        /// <summary>
        /// INTERNAL: Attempts to set a field or property on an object using reflection.
        /// Tries field first, then property. Handles both public and non-public members.
        /// </summary>
        /// <param name="target">The target object to set the member on.</param>
        /// <param name="memberName">The name of the field or property.</param>
        /// <param name="value">The value to set.</param>
        /// <returns><c>true</c> if the member was successfully set; otherwise, <c>false</c>.</returns>
        internal static bool TrySetFieldOrProperty(object? target, string memberName, object? value)
        {
            if (target == null)
                return false;

            var type = target.GetType();
            const BindingFlags flags = InstanceMemberFlags;
            
            // Try field first
            var fi = GetField(type, memberName, flags);
            if (fi != null)
            {
                try
                {
                    if (CanAssignValue(fi.FieldType, value))
                    {
                        fi.SetValue(target, value);
                        return true;
                    }
                }
                catch
                {
                    // ignored
                }
            }
            
            // Try property
            var pi = GetProperty(type, memberName, flags);
            if (pi != null && pi.CanWrite)
            {
                try
                {
                    if (CanAssignValue(pi.PropertyType, value))
                    {
                        pi.SetValue(target, value);
                        return true;
                    }
                }
                catch
                {
                    // ignored
                }
            }

            foreach (string backingFieldName in GetBackingFieldNames(memberName))
            {
                var backingField = GetField(type, backingFieldName, flags);
                if (backingField == null)
                    continue;

                try
                {
                    if (CanAssignValue(backingField.FieldType, value))
                    {
                        backingField.SetValue(target, value);
                        return true;
                    }
                }
                catch
                {
                    // ignored
                }
            }

            return false;
        }

        /// <summary>
        /// INTERNAL: Attempts to get a field or property value from an object using reflection.
        /// Tries field first, then property. Handles both public and non-public members.
        /// </summary>
        /// <param name="target">The target object to get the member from.</param>
        /// <param name="memberName">The name of the field or property.</param>
        /// <returns>The value of the member, or <c>null</c> if not found or inaccessible.</returns>
        internal static object? TryGetFieldOrProperty(object target, string memberName)
        {
            var type = target.GetType();
            const BindingFlags flags = InstanceMemberFlags;
            
            // Try field first
            var fi = GetField(type, memberName, flags);
            if (fi != null)
            {
                try
                {
                    return fi.GetValue(target);
                }
                catch
                {
                    // ignored
                }
            }
            
            // Try property
            var pi = GetProperty(type, memberName, flags);
            if (pi != null && pi.CanRead)
            {
                try
                {
                    return pi.GetValue(target);
                }
                catch
                {
                    // ignored
                }
            }

            foreach (string backingFieldName in GetBackingFieldNames(memberName))
            {
                var backingField = GetField(type, backingFieldName, flags);
                if (backingField == null)
                    continue;

                try
                {
                    return backingField.GetValue(target);
                }
                catch
                {
                    // ignored
                }
            }

            return null;
        }

        private static FieldInfo? GetField(Type? type, string fieldName, BindingFlags bindingFlags)
        {
            while (type != null && type != typeof(object))
            {
                var field = type.GetField(fieldName, bindingFlags);
                if (field != null)
                    return field;

                type = type.BaseType;
            }

            return null;
        }

        private static PropertyInfo? GetProperty(Type? type, string propertyName, BindingFlags bindingFlags)
        {
            while (type != null && type != typeof(object))
            {
                var property = type.GetProperty(propertyName, bindingFlags);
                if (property != null)
                    return property;

                type = type.BaseType;
            }

            return null;
        }

        /// <summary>
        /// INTERNAL: Attempts to get a static field or property value from a type using reflection.
        /// Tries field first, then property. Handles both public and non-public members.
        /// Fields on Mono are typically properties on IL2CPP.
        /// </summary>
        /// <param name="type">The type to get the static member from.</param>
        /// <param name="memberName">The name of the field or property.</param>
        /// <returns>The value of the member, or <c>null</c> if not found or inaccessible.</returns>
        internal static object? TryGetStaticFieldOrProperty(Type type, string memberName)
        {
            const BindingFlags flags = StaticMemberFlags;
            
            // Try field first
            var fi = GetField(type, memberName, flags);
            if (fi != null)
            {
                try
                {
                    return fi.GetValue(null);
                }
                catch
                {
                    // ignored
                }
            }
            
            // Try property
            var pi = GetProperty(type, memberName, flags);
            if (pi != null && pi.CanRead)
            {
                try
                {
                    return pi.GetValue(null);
                }
                catch
                {
                    // ignored
                }
            }

            foreach (string backingFieldName in GetBackingFieldNames(memberName))
            {
                var backingField = GetField(type, backingFieldName, flags);
                if (backingField == null)
                    continue;

                try
                {
                    return backingField.GetValue(null);
                }
                catch
                {
                    // ignored
                }
            }

            return null;
        }

        /// <summary>
        /// INTERNAL: Attempts to set a static field or property value on a type using reflection.
        /// Tries field first, then property. Handles both public and non-public members.
        /// Fields on Mono are typically properties on IL2CPP.
        /// </summary>
        /// <param name="type">The type to set the static member on.</param>
        /// <param name="memberName">The name of the field or property.</param>
        /// <param name="value">The value to set.</param>
        internal static void TrySetStaticFieldOrProperty(Type type, string memberName, object? value)
        {
            const BindingFlags flags = StaticMemberFlags;
            
            // Try field first
            var fi = GetField(type, memberName, flags);
            if (fi != null)
            {
                try
                {
                    if (CanAssignValue(fi.FieldType, value))
                    {
                        fi.SetValue(null, value);
                        return;
                    }
                }
                catch
                {
                    // ignored
                }
            }
            
            // Try property
            var pi = GetProperty(type, memberName, flags);
            if (pi != null && pi.CanWrite)
            {
                try
                {
                    if (CanAssignValue(pi.PropertyType, value))
                    {
                        pi.SetValue(null, value);
                        return;
                    }
                }
                catch
                {
                    // ignored
                }
            }

            foreach (string backingFieldName in GetBackingFieldNames(memberName))
            {
                var backingField = GetField(type, backingFieldName, flags);
                if (backingField == null)
                    continue;

                try
                {
                    if (CanAssignValue(backingField.FieldType, value))
                    {
                        backingField.SetValue(null, value);
                        return;
                    }
                }
                catch
                {
                    // ignored
                }
            }
        }

        private static string[] GetBackingFieldNames(string memberName) =>
        [
            $"<{memberName}>k__BackingField",
            $"_{memberName}_k__BackingField"
        ];

        private static bool CanAssignValue(Type memberType, object? value)
        {
            if (value != null)
                return memberType.IsInstanceOfType(value);

            return !memberType.IsValueType || Nullable.GetUnderlyingType(memberType) != null;
        }
    }
}
