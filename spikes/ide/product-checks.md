# Product IDE checks for `docs/research/ide-report.md`

At the end you have a filled results block for VS Code and one for Visual Studio. They go into the product tables of the report. Each IDE takes about 20 minutes.

These checks run the real `VerificationGlue.Tests` framework and generator on `samples/TestsGettingStarted`, not the hand-written spike. `Product.slnx` in this directory holds only that sample. Its project references build the framework and the generators from `src`.

Each step says what to do and what a pass looks like. When a step does not match its pass, write what you saw next to its ID in the results block.

All line numbers refer to `samples/TestsGettingStarted/CartTests.cs`:

```csharp
30    [VerifyTest]
31    public void Total_adds_the_line_prices()
32    {
33        var prices = Mock.Of<IPrices>();
34        prices.PriceOf("apple").Returns(3);
35        prices.PriceOf("pear").Returns(4);
36        var cart = new Cart(prices);
37
38        cart.Add("apple", 2);
39        cart.Add("pear", 1);
40
41        Verify(cart.Total == 10);
42    }
43
44    [VerifyTest]
45    public async Task Checkout_empties_the_cart(CancellationToken cancellationToken)
46    {
47        var cart = new Cart(Mock.Of<IPrices>());
48        cart.Add("apple", 1);
49
50        await cart.CheckoutAsync(cancellationToken);
51
52        Verify(cart.Total == 0);
53    }
```

## 0. Build once

From this directory, `spikes/ide`:

```sh
dotnet --version              # must print 10.0.403
dotnet build Product.slnx     # must end with "Build succeeded"
```

On Windows, install the .NET SDK 10.0.403 first. `global.json` here does not roll forward.

## Two passes

Run P1 to P12 twice.

1. **Pass A, tier 3 off.** Add `<PropertyGroup><VerificationGlueRewrite>false</VerificationGlueRewrite></PropertyGroup>` to `TestsGettingStarted.csproj`, rebuild, and refresh the test tree. The runner calls the methods you see. Undo the edit when you are done.
2. **Pass B, tier 3 on.** Leave `TestsGettingStarted.csproj` as it is. Tier 3 is on by default, so the runner calls the generated `__Verified` copies.

## VS Code

### Set up

1. Write down the version from **Code > About Visual Studio Code**, or **Help > About** on Windows.
2. Install **C# Dev Kit** by Microsoft, which also installs **C#**. Write down both versions from each extension's page.
3. Open **Settings**, search for `useTestingPlatformProtocol`, and tick **Dotnet > Test Window: Use Testing Platform Protocol**. Reload the window when asked.
4. **File > Open Folder**, pick `spikes/ide`. When C# Dev Kit asks which solution to open, pick `Product.slnx`.
5. Open the **Testing** view (the flask icon). Click **Refresh Tests** if the tree is empty.

Before each debugging check, use **Run > Remove All Breakpoints**. Start a debug session with the **Debug Test** icon next to the test in the Testing view. Step Into is F11, Step Over is F10, Step Out is Shift+F11.

## Visual Studio

### Set up

1. Write down the version from **Help > About Microsoft Visual Studio**.
2. Under **Tools > Options > Environment > Preview Features**, tick **Use testing platform server mode** if your version lists it. Restart when asked.
3. Under **Tools > Options > Debugging > General**, make sure **Enable Just My Code** is on.
4. **File > Open > Project/Solution**, pick `spikes/ide/Product.slnx`.
5. **Build > Build Solution**, then open **Test > Test Explorer**.

Before each debugging check, use **Debug > Delete All Breakpoints**. Start a debug session by right-clicking the test in Test Explorer and choosing **Debug**. Step Into is F11, Step Over is F10, Step Out is Shift+F11.

## The checks

| ID | Do | Pass |
|---|---|---|
| P1 | Expand the tree under `TestsGettingStarted`. | `Total_adds_the_line_prices` and `Checkout_empties_the_cart` appear under `TestsGettingStarted` > `CartTests`, or as a flat list. |
| P2 | Run all tests from the top of the tree. | Both pass. |
| P3 | Run `Total_adds_the_line_prices` alone from the tree. | Only that test gets a new result, and it passes. |
| P4 | Open `Checkout_empties_the_cart` from the tree. In VS Code use **Go to Test**. In Visual Studio double-click it. | `CartTests.cs` opens at line 45 or within one line of it. |
| P5 | Set a breakpoint on line 38. Debug `Total_adds_the_line_prices`. | The breakpoint is a filled red dot and the debugger stops on line 38 of `CartTests.cs`. |
| P6 | While stopped on line 38, press Step Over three times. | The steps show lines 39, 41 and 42 in that order. |
| P7 | Stop the session. Set a breakpoint on line 41. Debug `Total_adds_the_line_prices`. Press Step Into. | It stops on 41. Step Into goes to line 16, the `Total` getter, or straight to line 42. |
| P8 | Stop the session. Set a breakpoint on line 52. Debug `Checkout_empties_the_cart`. | It stops on line 52 of `CartTests.cs`. |
| P9 | While stopped on line 38 in a new `Total_adds_the_line_prices` session, look at the call stack. | The top frame is at `CartTests.cs` line 38. In pass B its name is `Total_adds_the_line_prices__Verified`. |
| P10 | Look back over P5 to P9. | No step opened a generated `.g.cs` file. |
| P11 | Change line 41 to `Verify(cart.Total == 11);`, rebuild, and run `Total_adds_the_line_prices`. Undo the change after. | The test fails. The message names `cart.Total == 11`. In pass B it also shows `cart.Total = 10`. |
| P12 | Click the failed result's stack frame, or its link to the source. | `CartTests.cs` opens at line 41. |

## Results block

Copy this, replace each `?` with `pass` or a short description of what you saw, and send it back.

```text
VS Code version: ?   C# Dev Kit: ?   C#: ?   OS: ?
A: P1 ?  P2 ?  P3 ?  P4 ?  P5 ?  P6 ?  P7 ?  P8 ?  P9 ?  P10 ?  P11 ?  P12 ?
B: P1 ?  P2 ?  P3 ?  P4 ?  P5 ?  P6 ?  P7 ?  P8 ?  P9 ?  P10 ?  P11 ?  P12 ?

Visual Studio version: ?
A: P1 ?  P2 ?  P3 ?  P4 ?  P5 ?  P6 ?  P7 ?  P8 ?  P9 ?  P10 ?  P11 ?  P12 ?
B: P1 ?  P2 ?  P3 ?  P4 ?  P5 ?  P6 ?  P7 ?  P8 ?  P9 ?  P10 ?  P11 ?  P12 ?
```
