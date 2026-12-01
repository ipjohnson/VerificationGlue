using System;

namespace VerificationGlue.Tests.AspNetCore;

/// <summary>
/// Marks a partial class as the entry type of the app assembly that declares <typeparamref name="TApp"/>.
/// A generator makes the class implement <see cref="IWebAppEntry"/>, so <c>[WebApp&lt;TEntry&gt;]</c> can name it.
/// </summary>
/// <typeparam name="TApp">
/// A type the app declares, such as <c>Program</c>. Any type the test project can see works, so an app
/// with an internal or static <c>Program</c> can name one of its public types.
/// </typeparam>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class WebAppEntryAttribute<TApp> : Attribute;
