using System;
using System.Collections.Generic;
using System.Reflection;
using VerificationGlue.Data;

namespace VerificationGlue.Tests;

internal static partial class FailureRecord
{
    /// <summary>The version of VerificationGlue.Data that the <c>data</c> line names, because a new version can change a list.</summary>
    internal static readonly string DataVersion =
        typeof(Generate).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    /// <summary>
    /// Each value that the attempt generated, made again by replaying its stream, or the exception the replay threw.
    /// A value that <c>Generate.Populate</c> filled is not replayed, because the caller made it.
    /// </summary>
    private static List<Replayed> Replay(TestContext context)
    {
        var replayed = new List<Replayed>();
        foreach (var value in context.Generated.Values)
        {
            if (value.Instance is not null)
            {
                replayed.Add(new Replayed(value, null, null));
                continue;
            }

            try
            {
                replayed.Add(new Replayed(value, value.Replay(), null));
            }
            catch (Exception thrown)
            {
                replayed.Add(new Replayed(value, null, thrown));
            }
        }

        return replayed;
    }

    /// <summary>The <c>data</c> line of an attempt that generated data: its seed and where the seed came from, the language and the package version.</summary>
    private static GeneratedRun? Data(TestContext context, List<Replayed> replayed) =>
        replayed.Count == 0 ? null : new GeneratedRun(context.GenerateSeed, context.GenerateSeedFixed, TestRun.Seed, context.GenerateCulture);

    /// <summary>
    /// The <c>generated</c> section: each value that a <c>Generate.A</c>, <c>Many</c> or <c>Populate</c> call made, with
    /// its call, its file and line, and its value as it was generated. The JSON file also holds the seed of its stream,
    /// the paths its overrides set, the rule that filled each member and the choice sequence.
    /// </summary>
    private static RecordNode Generated(List<Replayed> replayed, RecordPaths paths, RecordForm form)
    {
        var section = RecordNode.Array();
        var calls = replayed.FindAll(entry => entry.Value.Parameter is null);
        for (var i = 0; i < calls.Count && i < form.Limits.Generated; i++)
        {
            var entry = calls[i];
            var value = entry.Value;
            var node = RecordNode.Object().Add("call", value.Call);
            if (value.File.Length > 0)
            {
                node.Add("file", paths.Relative(value.File)).Add("line", value.Line);
            }

            node.Add("type", TestRuntime.ShortName(value.Type));
            AddValue(node, entry, form, "generated[" + i + "]");
            section.Add(node);
        }

        if (calls.Count > form.Limits.Generated)
        {
            section.Add(RecordNode.CutMarker(calls.Count - form.Limits.Generated));
            form.LeftOut("generated", calls.Count - form.Limits.Generated);
        }

        return section;
    }

    /// <summary>
    /// Adds the value of <paramref name="entry"/> to <paramref name="node"/>: the replayed value and the rule it breaks,
    /// the instance that <c>Populate</c> filled as it is now, or why the replay failed. The JSON file adds how the
    /// plan made it.
    /// </summary>
    private static void AddValue(RecordNode node, Replayed entry, RecordForm form, string path)
    {
        if (entry.Result is { } result)
        {
            node.Add("value", form.Values.Write(result.Value, path));
            if (result.Broken is { } broken)
            {
                node.Add("broken", RecordNode.Object()
                    .Add("path", broken.Path)
                    .Add("rule", broken.Rule.ToString())
                    .Add("from", broken.From)
                    .Add("text", broken.Text));
            }
        }
        else if (entry.Value.Instance is { } instance)
        {
            node.AddFlag("filled", true).Add("value", form.Values.Write(instance, path));
        }
        else
        {
            node.Add("notReplayed", Describe(entry.Thrown!));
        }

        if (!ReferenceEquals(form.Limits, RecordLimits.File))
        {
            return;
        }

        node.Add("seed", entry.Value.Seed);
        if (entry.Result is { } replayed)
        {
            node.AddFlag("overran", replayed.Overran);
            if (replayed.Overridden.Count > 0)
            {
                node.Add("overridden", Strings(replayed.Overridden));
            }

            var members = RecordNode.Array();
            foreach (var member in replayed.Members)
            {
                members.Add(RecordNode.Object().Add("path", member.Path).Add("pattern", member.Pattern).Add("reason", member.Reason));
            }

            if (members.Items.Count > 0)
            {
                node.Add("members", members);
            }
        }

        var choices = RecordNode.Array();
        foreach (var choice in entry.Value.Source.Choices)
        {
            choices.Add(RecordNode.Number(choice));
        }

        node.Add("choices", choices);
    }

    /// <summary>The node of the <c>data</c> line.</summary>
    private static RecordNode DataNode(GeneratedRun data)
    {
        var node = RecordNode.Object().Add("seed", data.Seed);
        if (data.Fixed)
        {
            node.AddFlag("fixed", true);
        }
        else
        {
            node.Add("runSeed", data.RunSeed);
        }

        return node.Add("culture", data.Culture).Add("version", DataVersion);
    }

    /// <summary>A generated value and its replay, or the exception the replay threw. Both are null for a value that <c>Populate</c> filled.</summary>
    private sealed record Replayed(GeneratedValue Value, ReplayedValue? Result, Exception? Thrown);
}

/// <summary>
/// The seed of an attempt that generated data: the test's seed, whether <c>[Seed]</c> fixed it, the run's seed that
/// <c>--vg-seed</c> sets, and the language of the data.
/// </summary>
internal sealed record GeneratedRun(long Seed, bool Fixed, long RunSeed, string Culture);
