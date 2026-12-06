; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
VG0012 | VerificationGlue | Warning | HelperAnalyzer
VG0015 | VerificationGlue | Info | ShouldlyAnalyzer

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
VG0005 | VerificationGlue | Info | RewriteAnalyzer
VG0006 | VerificationGlue | Info | RewriteAnalyzer
VG0008 | VerificationGlue | Info | RewriteAnalyzer
VG0009 | VerificationGlue | Warning | LambdaAnalyzer

; VG0013 (TierAnalyzer) was added and removed in this release. It never shipped, so release
; tracking (RS2007) allows no Removed entry for it.
