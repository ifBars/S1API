using System.Reflection;
using HarmonyLib;

namespace S1API.Tests.Internal.Patches;

public sealed class HarmonyPatchTargetTests
{
    private const BindingFlags AllDeclared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
        BindingFlags.Static | BindingFlags.DeclaredOnly;

    [Fact]
    public void AttributePatchesNameExactlyOneGameMethod()
    {
        List<string> problems = FindUnresolvablePatchTargets();
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    // 0.4.8 IL2CPP inlines these into every caller, so a patch on them compiles and applies but never runs.
    [Theory]
    [InlineData("LoadManager", "QueueLoadRequest")]
    [InlineData("PlayerHealth", "TakeDamage")]
#if IL2CPPMELON
    [InlineData("NPC", "Awake")]
#endif
    public void MethodsInlinedOnIl2CppAreNotPatched(string typeName, string methodName)
    {
        Assert.Empty(FindPatches(info => info.declaringType?.Name == typeName && info.methodName == methodName));
    }

    // A patch on a game constructor applies without an error on IL2CPP, but native code never reaches it.
    [Fact]
    public void GameConstructorsAreNotPatched()
    {
        Assert.Empty(FindPatches(info => info.methodType == MethodType.Constructor));
    }

    private static List<string> FindPatches(Func<HarmonyMethod, bool> matches)
    {
        IEnumerable<string> patches =
            from patchClass in AllTypes(typeof(global::S1API.Internal.Patches.NPCPatches).Assembly)
            let classInfo = HarmonyMethodExtensions.GetFromType(patchClass)
            where classInfo.Count > 0
            from patch in patchClass.GetMethods(AllDeclared)
            let methodInfo = HarmonyMethodExtensions.GetFromMethod(patch)
            where methodInfo.Count > 0
            let info = HarmonyMethod.Merge(classInfo.Concat(methodInfo).ToList())
            where matches(info)
            select $"{patchClass.FullName}.{patch.Name}";

        return patches.ToList();
    }

    private static List<string> FindUnresolvablePatchTargets()
    {
        var problems = new List<string>();
        foreach (Type patchClass in AllTypes(typeof(global::S1API.Internal.Patches.NPCPatches).Assembly))
        {
            List<HarmonyMethod> classInfo = HarmonyMethodExtensions.GetFromType(patchClass);
            if (classInfo.Count == 0 ||
                patchClass.GetMethod("TargetMethod", AllDeclared) != null ||
                patchClass.GetMethod("TargetMethods", AllDeclared) != null)
            {
                continue;
            }

            foreach (MethodInfo patch in patchClass.GetMethods(AllDeclared))
            {
                List<HarmonyMethod> methodInfo = HarmonyMethodExtensions.GetFromMethod(patch);
                if (methodInfo.Count == 0)
                    continue;

                HarmonyMethod info = HarmonyMethod.Merge(classInfo.Concat(methodInfo).ToList());
                if (info.declaringType == null || info.methodName == null ||
                    (info.methodType != null && info.methodType != MethodType.Normal))
                {
                    continue;
                }

                string target = $"{info.declaringType.FullName}.{info.methodName}";
                int matches = CountMatches(info);
                if (matches != 1)
                {
                    problems.Add(
                        $"{patchClass.FullName}.{patch.Name} -> {target}: " +
                        (matches == 0 ? "no such method" : $"{matches} methods match"));
                }
            }
        }

        return problems;
    }

    private static int CountMatches(HarmonyMethod info)
    {
        // HarmonyX folds ref/out/pointer variations into argumentTypes when it reads the attribute.
        Type[]? wanted = info.argumentTypes;
        for (Type? type = info.declaringType; type != null; type = type.BaseType)
        {
            MethodInfo[] named = type.GetMethods(AllDeclared)
                .Where(m => m.Name == info.methodName)
                .ToArray();
            if (named.Length == 0)
                continue;

            return wanted == null
                ? named.Length
                : named.Count(m => m.GetParameters().Select(p => p.ParameterType).SequenceEqual(wanted));
        }

        return 0;
    }

    private static IEnumerable<Type> AllTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t != null)!;
        }
    }
}
