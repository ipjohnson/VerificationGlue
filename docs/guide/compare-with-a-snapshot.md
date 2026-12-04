# Compare output with a reviewed snapshot

At the end of this page you can compare generated text or serialized output with a file that a person reviewed, read what changed when it differs, and approve a change on purpose. Values that change from run to run, such as GUIDs and timestamps, are replaced before the comparison.

`VerifySnapshot` is in the VerificationGlue package and works in any test framework. The code on this page is in `samples/TestsSnapshots`, which runs on VerificationGlue.Tests. CI runs it against the verified files in its `Snapshots` folder.

## Compare text with a verified file

Pass the text to `VerifySnapshot`:

<!-- snippet: snapshot-first -->
<a id='snippet-snapshot-first'></a>
```cs
[VerifyTest]
public void Renders_the_invoice()
{
    var invoice = Invoice.Create("Ada", new InvoiceLine("pen", 2, 1.50m), new InvoiceLine("ink", 1, 4.00m));

    VerifySnapshot(invoice.Render(), options => options.ScrubGuids().ScrubDateTimes());
}
```
<sup><a href='/samples/TestsSnapshots/InvoiceTests.cs#L11-L19' title='Snippet source file'>snippet source</a> | <a href='#snippet-snapshot-first' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The test compares the text with `Snapshots/InvoiceTests.Renders_the_invoice.verified.txt` in the test project. The file name is the test class, the method and `.verified.txt`. Line endings and a final line break do not count.

The package's build targets record the test project's directory in its runtime configuration, so the test finds the folder when it runs from `bin`, under Native AOT, and when the build maps source paths for Source Link. A project that is not a test project gets the same value when it sets the `VerificationGlueProjectDirectory` property.

## Read a failure

The first run has no verified file. The test fails, writes the text to `InvoiceTests.Renders_the_invoice.received.txt` next to where the verified file belongs, and names both files. No run creates a verified file on its own.

When the verified file exists and the text differs, the message shows the lines that differ. A line that starts with `-` is in the verified file, and a line that starts with `+` is in the received text. Two lines around each change give the context, and the header of each part gives its first line and its number of lines in each file. This run of the sample had a verified file with an older price for ink:

```text
VerifySnapshot failed: InvoiceTests.Renders_the_invoice
  the received text differs from the verified file
  verified: /repo/samples/TestsSnapshots/Snapshots/InvoiceTests.Renders_the_invoice.verified.txt
  received: /repo/samples/TestsSnapshots/Snapshots/InvoiceTests.Renders_the_invoice.received.txt
    @@ -3,4 +3,4 @@
      Issued: DateTime_1
      2 x pen at 1.50 = 3.00
    - 1 x ink at 3.50 = 3.50
    - Total: 6.50
    + 1 x ink at 4.00 = 4.00
    + Total: 7.00
  Review the received file. To approve it, rename it to InvoiceTests.Renders_the_invoice.verified.txt, or run the tests again with VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1 outside CI.
  at InvoiceTests.cs:17
```

`test/VerificationGlue.Specs/SnapshotSpecs.cs` checks the lines of this message for a missing file and for a different one.

The message lists up to 40 lines of the difference. The received file holds all of the text.

## Approve a change

Review the received file. When it holds the text you want:

- Rename it to the verified file, or
- Run the tests again with `VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1`. Each test whose text differs then writes it as the verified file, deletes the received file and passes.

Commit the verified files and add `*.received.*` to `.gitignore`.

`VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1` has no effect while a CI variable is set: `CI`, `TF_BUILD`, `GITHUB_ACTIONS`, `TEAMCITY_VERSION`, `JENKINS_URL` or `BUILDKITE`. `CI=false` and `CI=0` do not count. A CI run therefore fails on a missing or different file and never writes a verified file, even when the variable is set by mistake. The failure says that the variable had no effect.

## Replace values that change from run to run

The invoice above has a new GUID and the current time in each run. `ScrubGuids` replaces each distinct GUID with `Guid_1`, `Guid_2` and so on, in the order they first appear. `ScrubDateTimes` does the same for ISO 8601 dates with a time, such as `2026-12-03T14:22:44.147+00:00`, with `DateTime_1`. The same value gets the same number each time, so the verified file still shows which values were equal. The verified file of the invoice holds:

<!-- snippet: samples/TestsSnapshots/Snapshots/InvoiceTests.Renders_the_invoice.verified.txt -->
<a id='snippet-samples/TestsSnapshots/Snapshots/InvoiceTests.Renders_the_invoice.verified.txt'></a>
```txt
Invoice Guid_1
Customer: Ada
Issued: DateTime_1
2 x pen at 1.50 = 3.00
1 x ink at 4.00 = 4.00
Total: 7.00
```
<sup><a href='/samples/TestsSnapshots/Snapshots/InvoiceTests.Renders_the_invoice.verified.txt#L1-L6' title='Snippet source file'>snippet source</a> | <a href='#snippet-samples/TestsSnapshots/Snapshots/InvoiceTests.Renders_the_invoice.verified.txt' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

Three more methods replace other values:

- `Scrub(value, replacement)` replaces each occurrence of a string, such as a temporary path.
- `Scrub(regex, replacement)` replaces each match of a `Regex`, as `Regex.Replace` does.
- `ScrubNumbered(regex, label)` replaces each distinct match with the label and a number, as `ScrubGuids` does.

The scrubbers run in the order you add them.

## Give each snapshot its own name

Each row of a test gets its own file under VerificationGlue.Tests. The file name holds the row's values:

<!-- snippet: snapshot-rows -->
<a id='snippet-snapshot-rows'></a>
```cs
[VerifyTest]
[Row("pen", 2)]
[Row("ink", 1)]
public void Renders_one_line(string item, int qty) =>
    VerifySnapshot(Sample.Line(new InvoiceLine(item, qty, 1.50m)));
```
<sup><a href='/samples/TestsSnapshots/InvoiceTests.cs#L21-L27' title='Snippet source file'>snippet source</a> | <a href='#snippet-snapshot-rows' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The two rows compare with `InvoiceTests.Renders_one_line('pen', 2).verified.txt` and `InvoiceTests.Renders_one_line('ink', 1).verified.txt`. A row with a `TestRow.Key` uses the key, such as `Bills[ann]`, and a row from a source with `DeterministicReplay` uses its index, such as `Pays[#0]`. A second row with the same values ends with `#2`. The rows run in parallel, and each writes only its own files.

Several snapshots in one test need a name each. Pass it as the second argument, or with `Name` among the options:

<!-- snippet: snapshot-names -->
<a id='snippet-snapshot-names'></a>
```cs
[VerifyTest]
public void Renders_the_header_and_the_footer()
{
    VerifySnapshot(Sample.Header(), options => options.Name("header").ScrubGuids().ScrubDateTimes());
    VerifySnapshot(Sample.Footer(), "footer");
}
```
<sup><a href='/samples/TestsSnapshots/InvoiceTests.cs#L29-L36' title='Snippet source file'>snippet source</a> | <a href='#snippet-snapshot-names' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The names come after the test's name: `InvoiceTests.Renders_the_header_and_the_footer.header.verified.txt` and `InvoiceTests.Renders_the_header_and_the_footer.footer.verified.txt`. When two calls in one run give one file different text, the failure tells you to give each call its own name, and `VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1` does not overwrite the file that the first call wrote.

`VerifySnapshot` throws at the first file that differs, so the next snapshot of the test is not compared. Use `CheckSnapshot` in a `VerifyScope` to compare each one and write each received file. The scope reports every failure when it ends, as [Soft checks in a VerifyScope](check.md) describes.

## Compare serialized output

`Json` writes JSON text indented by two spaces, one member per line, so a difference shows on the line of the member that changed. The files end with `.json`:

<!-- snippet: snapshot-json -->
<a id='snippet-snapshot-json'></a>
```cs
[VerifyTest]
public void Serializes_the_invoice()
{
    var json = JsonSerializer.Serialize(Sample, InvoiceJson.Default.Invoice);

    VerifySnapshot(json, options => options.Json().ScrubGuids().ScrubDateTimes());
}
```
<sup><a href='/samples/TestsSnapshots/InvoiceTests.cs#L38-L46' title='Snippet source file'>snippet source</a> | <a href='#snippet-snapshot-json' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The serializer comes from your code. A source-generated `JsonSerializerContext`, as here, also works under Native AOT. Text that is not JSON fails the test with the reader's error. `Extension("html")` sets another extension for other text.

## Use another test framework

In xunit, NUnit, MSTest or TUnit the file name starts with the name of the calling file and the calling method. Those frameworks do not tell VerificationGlue which row runs, so put the row's values in the name:

<!-- snippet: snapshot-rows-in-xunit -->
<a id='snippet-snapshot-rows-in-xunit'></a>
```cs
[Theory]
[InlineData("pen", 2)]
[InlineData("ink", 1)]
public void Renders_one_line(string item, int qty) =>
    VerifySnapshot($"{qty} x {item}", name: $"{item}-{qty}");
```
<sup><a href='/samples/VerifyInXunit/SnapshotTests.cs#L8-L14' title='Snippet source file'>snippet source</a> | <a href='#snippet-snapshot-rows-in-xunit' title='Start of snippet'>anchor</a></sup>
<!-- endSnippet -->

The rows compare with `SnapshotTests.Renders_one_line.pen-2.verified.txt` and `SnapshotTests.Renders_one_line.ink-1.verified.txt`. To name rows from the framework instead, set `SnapshotSettings.CurrentTestName` once to a function that returns the name of the running test.

The calling method names the file, so a helper method that calls `VerifySnapshot` for several tests names every file after itself. Give such a helper a `[CallerMemberName] string? member = null` parameter and pass it on as the `member` argument.

## Choose the folder

`Directory(path)` sets the folder of the files. A relative path starts at the test project's directory. The default is `Snapshots`.
