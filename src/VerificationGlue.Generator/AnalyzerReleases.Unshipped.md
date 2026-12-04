; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
VG0012 | VerificationGlue | Warning | HelperAnalyzer
VG0013 | VerificationGlue | Warning | TierAnalyzer, reported only when VerificationGlueTierSeverity is info, warning or error
VG0015 | VerificationGlue | Info | ShouldlyAnalyzer

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
VG0009 | VerificationGlue | Warning | LambdaAnalyzer
