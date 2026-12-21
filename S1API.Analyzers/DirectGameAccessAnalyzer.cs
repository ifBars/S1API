using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace S1API.Analyzers
{
    /// <summary>
    /// Warns when a mod uses a member marked <c>[DirectGameAccess]</c> in a build that is not driven by the
    /// S1Interop source compiler, because that build only works on the runtime it was compiled for.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class DirectGameAccessAnalyzer : DiagnosticAnalyzer
    {
        /// <summary>
        /// The diagnostic ID reported for direct game access outside an S1Interop build.
        /// </summary>
        public const string DiagnosticId = "S1API001";

        private const string MarkerAttribute = "S1API.GameAccess.DirectGameAccessAttribute";
        private const string CompilerProperty = "build_property.S1InteropCompilerRuntime";

        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            DiagnosticId,
            "Direct game access ties this build to one runtime",
            "'{0}' uses a game type that differs between Mono and IL2CPP, so this build only works on the runtime it was compiled for. Build with the S1Interop source compiler, or suppress S1API001 if you ship a separate build per runtime.",
            "Compatibility",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            helpLinkUri: "https://github.com/ifBars/S1API/blob/stable/S1API/docs/direct-game-access.md");

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                // The S1Interop build files set this property; such a build produces both runtimes from one source.
                if (start.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue(CompilerProperty, out string? runtime)
                    && !string.IsNullOrWhiteSpace(runtime))
                    return;

                INamedTypeSymbol? marker = start.Compilation.GetTypeByMetadataName(MarkerAttribute);
                if (marker is null || SymbolEqualityComparer.Default.Equals(marker.ContainingAssembly, start.Compilation.Assembly))
                    return;

                start.RegisterOperationAction(
                    operation => Report(operation, ((IInvocationOperation)operation.Operation).TargetMethod, marker),
                    OperationKind.Invocation);
                start.RegisterOperationAction(
                    operation => Report(operation, ((IMethodReferenceOperation)operation.Operation).Method, marker),
                    OperationKind.MethodReference);
            });
        }

        private static void Report(OperationAnalysisContext context, IMethodSymbol method, INamedTypeSymbol marker)
        {
            foreach (AttributeData attribute in method.OriginalDefinition.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, marker))
                    continue;

                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    context.Operation.Syntax.GetLocation(),
                    method.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat)));
                return;
            }
        }
    }
}
