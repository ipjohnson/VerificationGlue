using System;

namespace VerificationGlue.Tests;

/// <summary>
/// The environment variables that coding agents set in the commands they run. A run in which one of them is
/// set to anything but an empty value prints the output for a coding agent, unless
/// <c>VERIFICATIONGLUE_AGENT</c> says otherwise. A new agent is one more line in <see cref="Names"/>.
/// </summary>
internal static class AgentVariables
{
    /// <summary>Set to <c>1</c> or <c>0</c>, it decides, and no other variable is read.</summary>
    public const string Override = "VERIFICATIONGLUE_AGENT";

    public static readonly string[] Names =
    [
        "AI_AGENT",
        "AMP_HOME",
        "ANTIGRAVITY_AGENT",
        "AUGMENT_AGENT",
        "CLAUDECODE",
        "CLAUDE_CODE_ENTRYPOINT",
        "CLINE_TASK_ID",
        "CODEX_SANDBOX",
        "CODEX_THREAD_ID",
        "COPILOT_AGENT",
        "CURSOR_AGENT",
        "DROID_CLI",
        "GEMINI_CLI",
        "GOOSE_TERMINAL",
        "KIMI_CLI",
        "OPENCODE",
        "QWEN_CODE",
        "ROO_CODE_TASK_ID",
    ];

    /// <summary>True when the run prints the output for a coding agent.</summary>
    public static bool Detected(Func<string, string?> read)
    {
        switch (read(Override))
        {
            case "1":
                return true;
            case "0":
                return false;
        }

        return Array.Exists(Names, name => !string.IsNullOrEmpty(read(name)));
    }
}
