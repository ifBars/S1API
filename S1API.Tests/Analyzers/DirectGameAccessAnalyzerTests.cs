using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using S1API.Analyzers;

namespace S1API.Tests.Analyzers;

public sealed class DirectGameAccessAnalyzerTests
{
    private const string Library = """
        namespace S1API.GameAccess
        {
            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class DirectGameAccessAttribute : System.Attribute { }
        }

        namespace S1API.Entities
        {
            public class NPC
            {
                public string ID => "";

                [S1API.GameAccess.DirectGameAccess]
                public object ToS1() => this;

                [S1API.GameAccess.DirectGameAccess]
                public static NPC FromS1(object npc) => new NPC();
            }
        }
        """;

    private const string Consumer = """
        using S1API.Entities;

        public static class Use
        {
            public static object Direct(NPC npc) => npc.ToS1();
            public static System.Func<object, NPC> Group() => NPC.FromS1;
            public static string Wrapped(NPC npc) => npc.ID;
        }
        """;

    [Fact]
    public async Task DirectCallsAreReportedInAnOrdinaryBuild()
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(Consumer, compilerRuntime: null);

        Assert.Equal(2, diagnostics.Length);
        Assert.All(diagnostics, diagnostic => Assert.Equal(DirectGameAccessAnalyzer.DiagnosticId, diagnostic.Id));
        Assert.Contains(diagnostics, diagnostic => diagnostic.GetMessage().Contains("NPC.ToS1()"));
        Assert.Contains(diagnostics, diagnostic => diagnostic.GetMessage().Contains("NPC.FromS1("));
    }

    [Fact]
    public async Task NothingIsReportedWhenTheSourceCompilerDrivesTheBuild()
    {
        Assert.Empty(await AnalyzeAsync(Consumer, compilerRuntime: "Il2Cpp"));
    }

    [Fact]
    public async Task TheDeclaringAssemblyIsNotReported()
    {
        Assert.Empty(await AnalyzeAsync(null, compilerRuntime: null));
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string? consumer, string? compilerRuntime)
    {
        string frameworkDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        MetadataReference[] platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            // Only the framework: the test host's list also holds the real S1API and the game assemblies.
            .Where(path => path.StartsWith(frameworkDirectory, StringComparison.OrdinalIgnoreCase))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);
        CSharpCompilation library = CSharpCompilation.Create(
            "S1API", new[] { CSharpSyntaxTree.ParseText(Library + (consumer is null ? "public static class Own { public static object Use(S1API.Entities.NPC npc) => npc.ToS1(); }" : "")) },
            platform, options);
        Assert.Empty(library.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        Compilation analyzed = library;
        if (consumer is not null)
        {
            using var image = new MemoryStream();
            Assert.True(library.Emit(image).Success);
            analyzed = CSharpCompilation.Create(
                "Mod", new[] { CSharpSyntaxTree.ParseText(consumer) },
                platform.Append(MetadataReference.CreateFromImage(image.ToArray())), options);
            Assert.Empty(analyzed.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        }

        var analyzerOptions = new AnalyzerOptions(
            ImmutableArray<AdditionalText>.Empty, new BuildProperties(compilerRuntime));
        return await analyzed
            .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new DirectGameAccessAnalyzer()), analyzerOptions)
            .GetAnalyzerDiagnosticsAsync();
    }

    private sealed class BuildProperties : AnalyzerConfigOptionsProvider
    {
        private readonly Values _global;

        public BuildProperties(string? compilerRuntime) => _global = new Values(compilerRuntime);

        public override AnalyzerConfigOptions GlobalOptions => _global;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _global;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _global;

        private sealed class Values : AnalyzerConfigOptions
        {
            private readonly string? _compilerRuntime;

            public Values(string? compilerRuntime) => _compilerRuntime = compilerRuntime;

            public override bool TryGetValue(string key, out string value)
            {
                value = _compilerRuntime ?? string.Empty;
                return key == "build_property.S1InteropCompilerRuntime" && _compilerRuntime is not null;
            }
        }
    }
}
