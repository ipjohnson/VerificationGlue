; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
VG0001 | VerificationGlue | Error | RewriteAnalyzer
VG0002 | VerificationGlue | Warning | VerifyAnalyzer
VG0003 | VerificationGlue | Warning | VerifyAnalyzer
VG0004 | VerificationGlue | Warning | VerifyAnalyzer
VG0005 | VerificationGlue | Info | RewriteAnalyzer
VG0006 | VerificationGlue | Info | RewriteAnalyzer
VG0007 | VerificationGlue | Warning | RewriteAnalyzer
VG0008 | VerificationGlue | Info | RewriteAnalyzer
VG0009 | VerificationGlue | Warning | LambdaAnalyzer, reported as Info unless VerificationGlueLambdaSeverity is set
VG0010 | VerificationGlue | Error | EquivalenceAnalyzer
VG0011 | VerificationGlue | Warning | EquivalenceAnalyzer
VG0012 | VerificationGlue | Warning | HelperAnalyzer
VG0013 | VerificationGlue | Warning | TierAnalyzer, reported only when VerificationGlueTierSeverity is info, warning or error
