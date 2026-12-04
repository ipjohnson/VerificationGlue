using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace VerificationGlue;

/// <summary>
/// The assertions. Import them with <c>using static VerificationGlue.VerifySyntax;</c>.
/// </summary>
/// <remarks>
/// Each method here gives a message from the source text of its argument, the name of the calling
/// file and the line of the call. The compiler fills in all three, so the message has them under
/// Native AOT and without the generator. With the generator running, an interceptor replaces each
/// call, names the file by its path from the project directory and adds a message for the shape of
/// the condition. In a method that tier 3 rewrites, the message also lists the values of the
/// condition's parts.
/// </remarks>
public static class VerifySyntax
{
    /// <summary>
    /// Throws a <see cref="VerifyException"/> when <paramref name="condition"/> is false. The failure
    /// includes <paramref name="message"/> when it is given.
    /// </summary>
    /// <param name="condition">The condition that must hold.</param>
    /// <param name="message">A string added to the failure message, or null.</param>
    /// <param name="expression">The source text of <paramref name="condition"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <returns>A value whose <see cref="VerifyResult.Because"/> adds a reason in tier 3.</returns>
    public static VerifyResult Verify(
        [DoesNotReturnIf(false)] bool condition,
        string? message = null,
        [CallerArgumentExpression(nameof(condition))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        if (!condition)
        {
            throw VerifyFailure.Static(expression, null, VerifyFailure.FileName(file), line, message);
        }

        return default;
    }

    /// <summary>
    /// Throws a <see cref="VerifyException"/> that includes <paramref name="message"/> when
    /// <paramref name="condition"/> is false. The holes of the message run only on failure.
    /// </summary>
    /// <param name="condition">The condition that must hold.</param>
    /// <param name="message">An interpolated string added to the failure message.</param>
    /// <param name="expression">The source text of <paramref name="condition"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <returns>A value whose <see cref="VerifyResult.Because"/> adds a reason in tier 3.</returns>
    public static VerifyResult Verify(
        [DoesNotReturnIf(false)] bool condition,
        [InterpolatedStringHandlerArgument(nameof(condition))] ref VerifyMessageHandler message,
        [CallerArgumentExpression(nameof(condition))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        if (!condition)
        {
            throw VerifyFailure.Static(expression, null, VerifyFailure.FileName(file), line, ref message);
        }

        return default;
    }

    /// <summary>
    /// Records a failure in the current <see cref="VerifyScope"/> when <paramref name="condition"/>
    /// is false, and returns so the caller continues. With no open scope it throws a
    /// <see cref="VerifyException"/> like <c>Verify</c>. The failure includes
    /// <paramref name="message"/> when it is given.
    /// </summary>
    /// <param name="condition">The condition that should hold.</param>
    /// <param name="message">A string added to the failure message, or null.</param>
    /// <param name="expression">The source text of <paramref name="condition"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void Check(
        bool condition,
        string? message = null,
        [CallerArgumentExpression(nameof(condition))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        if (!condition)
        {
            VerifyFailure.CheckFailed(expression, null, VerifyFailure.FileName(file), line, message);
        }
    }

    /// <summary>
    /// Throws a <see cref="VerifyException"/> when <paramref name="condition"/> returns false. With the
    /// generator running, the message lists the value of each part of the lambda's body in any
    /// method, and the body runs once. The failure includes <paramref name="message"/> when it is given.
    /// </summary>
    /// <param name="condition">A lambda that returns the condition that must hold, such as <c>() =&gt; order.Total == 40</c>.</param>
    /// <param name="message">A string added to the failure message, or null.</param>
    /// <param name="expression">The source text of <paramref name="condition"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void Verify(
        Func<bool> condition,
        string? message = null,
        [CallerArgumentExpression(nameof(condition))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        if (!condition())
        {
            throw VerifyFailure.Static(VerifyFailure.LambdaBody(expression), null, VerifyFailure.FileName(file), line, message);
        }
    }

    /// <summary>
    /// Records a failure in the current <see cref="VerifyScope"/> when <paramref name="condition"/>
    /// returns false, and returns so the caller continues. With no open scope it throws a
    /// <see cref="VerifyException"/>. With the generator running, the message lists the value of each
    /// part of the lambda's body, and the body runs once. The failure includes
    /// <paramref name="message"/> when it is given.
    /// </summary>
    /// <param name="condition">A lambda that returns the condition that should hold.</param>
    /// <param name="message">A string added to the failure message, or null.</param>
    /// <param name="expression">The source text of <paramref name="condition"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void Check(
        Func<bool> condition,
        string? message = null,
        [CallerArgumentExpression(nameof(condition))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
    {
        if (!condition())
        {
            VerifyFailure.CheckFailed(VerifyFailure.LambdaBody(expression), null, VerifyFailure.FileName(file), line, message);
        }
    }

    /// <summary>
    /// Runs <paramref name="action"/> and returns the exception it throws. Throws a
    /// <see cref="VerifyException"/> when it throws nothing, or throws an exception that is not a
    /// <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The exception type, or a base type of it.</typeparam>
    /// <param name="action">The code that must throw.</param>
    /// <param name="expression">The source text of <paramref name="action"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static T Throws<T>(
        Action action,
        [CallerArgumentExpression(nameof(action))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
        where T : Exception =>
        VerifyFailure.Throws<T>(action, expression, null, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Awaits <paramref name="action"/> and returns the exception it throws. Throws a
    /// <see cref="VerifyException"/> when it throws nothing, or throws an exception that is not a
    /// <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The exception type, or a base type of it.</typeparam>
    /// <param name="action">The code that must throw.</param>
    /// <param name="expression">The source text of <paramref name="action"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static Task<T> ThrowsAsync<T>(
        Func<Task> action,
        [CallerArgumentExpression(nameof(action))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
        where T : Exception =>
        VerifyFailure.ThrowsAsync<T>(action, expression, null, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Runs <paramref name="action"/> and returns the exception it throws. Throws a
    /// <see cref="VerifyException"/> when it throws nothing, or throws an exception whose type is
    /// not exactly <typeparamref name="T"/>. A type derived from <typeparamref name="T"/> fails.
    /// </summary>
    /// <typeparam name="T">The exact exception type.</typeparam>
    /// <param name="action">The code that must throw.</param>
    /// <param name="expression">The source text of <paramref name="action"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static T ThrowsExactly<T>(
        Action action,
        [CallerArgumentExpression(nameof(action))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
        where T : Exception =>
        VerifyFailure.ThrowsExactly<T>(action, expression, null, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Awaits <paramref name="action"/> and returns the exception it throws. Throws a
    /// <see cref="VerifyException"/> when it throws nothing, or throws an exception whose type is
    /// not exactly <typeparamref name="T"/>. A type derived from <typeparamref name="T"/> fails.
    /// </summary>
    /// <typeparam name="T">The exact exception type.</typeparam>
    /// <param name="action">The code that must throw.</param>
    /// <param name="expression">The source text of <paramref name="action"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static Task<T> ThrowsExactlyAsync<T>(
        Func<Task> action,
        [CallerArgumentExpression(nameof(action))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
        where T : Exception =>
        VerifyFailure.ThrowsExactlyAsync<T>(action, expression, null, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Returns the only item of <paramref name="items"/>. Throws a <see cref="VerifyException"/>
    /// that gives the count and the first items when there are none or more than one.
    /// </summary>
    /// <remarks>It throws inside a <see cref="VerifyScope"/> too, because a failure has no item to return.</remarks>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The items, of which there must be one.</param>
    /// <param name="expression">The source text of <paramref name="items"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static T Single<T>(
        IEnumerable<T>? items,
        [CallerArgumentExpression(nameof(items))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.Single(items, expression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Returns the only item of <paramref name="items"/> that matches <paramref name="predicate"/>.
    /// Throws a <see cref="VerifyException"/> that gives the count of matches and the first of them
    /// when none or more than one match.
    /// </summary>
    /// <remarks>It throws inside a <see cref="VerifyScope"/> too, because a failure has no item to return.</remarks>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="items">The items, of which one must match.</param>
    /// <param name="predicate">The test each item is matched with.</param>
    /// <param name="expression">The source text of <paramref name="items"/>. The compiler fills it in.</param>
    /// <param name="predicateExpression">The source text of <paramref name="predicate"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static T Single<T>(
        IEnumerable<T>? items,
        Func<T, bool> predicate,
        [CallerArgumentExpression(nameof(items))] string? expression = null,
        [CallerArgumentExpression(nameof(predicate))] string? predicateExpression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.Single(items, predicate, expression, predicateExpression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Returns <paramref name="value"/> as a <typeparamref name="T"/>. Throws a
    /// <see cref="VerifyException"/> that names the actual type when it is null or not a
    /// <typeparamref name="T"/>.
    /// </summary>
    /// <remarks>It throws inside a <see cref="VerifyScope"/> too, because a failure has no value to return.</remarks>
    /// <typeparam name="T">The type the value must have, or a base type of it.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="expression">The source text of <paramref name="value"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static T Is<T>(
        object? value,
        [CallerArgumentExpression(nameof(value))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.Is<T>(value, expression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Returns <paramref name="value"/> as a <typeparamref name="T"/>. Throws a
    /// <see cref="VerifyException"/> that names the actual type when it is null or its type is not
    /// exactly <typeparamref name="T"/>, so a value of a type derived from <typeparamref name="T"/> fails.
    /// </summary>
    /// <remarks>It throws inside a <see cref="VerifyScope"/> too, because a failure has no value to return.</remarks>
    /// <typeparam name="T">The type the value must have.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="expression">The source text of <paramref name="value"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static T IsExactly<T>(
        object? value,
        [CallerArgumentExpression(nameof(value))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.IsExactly<T>(value, expression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Throws a <see cref="VerifyException"/> when <paramref name="actual"/> is not equivalent to
    /// <paramref name="expected"/>. With the generator running, the two compare member by member
    /// with a comparer written for <typeparamref name="T"/>, and the message lists the path of each
    /// member that differs. Without the generator, they compare with <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    /// <remarks>It throws inside a <see cref="VerifyScope"/> too, like <c>Verify</c>. <c>CheckEquivalent</c> records the failure in the scope instead.</remarks>
    /// <typeparam name="T">The type of the two values.</typeparam>
    /// <param name="actual">The value the code produced.</param>
    /// <param name="expected">The value it should equal member by member.</param>
    /// <param name="actualExpression">The source text of <paramref name="actual"/>. The compiler fills it in.</param>
    /// <param name="expectedExpression">The source text of <paramref name="expected"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void VerifyEquivalent<T>(
        T actual,
        T expected,
        [CallerArgumentExpression(nameof(actual))] string? actualExpression = null,
        [CallerArgumentExpression(nameof(expected))] string? expectedExpression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.EquivalentWithoutGenerator("VerifyEquivalent", actual, expected, actualExpression, expectedExpression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Throws a <see cref="VerifyException"/> when <paramref name="actual"/> is not equivalent to
    /// <paramref name="expected"/>, with the comparison changed by <paramref name="options"/>, such as
    /// <c>options =&gt; options.Unordered(x =&gt; x.Lines).Ignore(x =&gt; x.Id)</c>. The generator reads
    /// the options from the call and never runs the member lambdas. Without the generator, the options have
    /// no effect and the two compare with <see cref="EqualityComparer{T}.Default"/>.
    /// </summary>
    /// <remarks>It throws inside a <see cref="VerifyScope"/> too, like <c>Verify</c>. <c>CheckEquivalent</c> records the failure in the scope instead.</remarks>
    /// <typeparam name="T">The type of the two values.</typeparam>
    /// <param name="actual">The value the code produced.</param>
    /// <param name="expected">The value it should equal member by member.</param>
    /// <param name="options">A lambda that calls <see cref="EquivalenceOptions{T}.Unordered"/> and <see cref="EquivalenceOptions{T}.Ignore"/> on its parameter.</param>
    /// <param name="actualExpression">The source text of <paramref name="actual"/>. The compiler fills it in.</param>
    /// <param name="expectedExpression">The source text of <paramref name="expected"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void VerifyEquivalent<T>(
        T actual,
        T expected,
        Func<EquivalenceOptions<T>, EquivalenceOptions<T>> options,
        [CallerArgumentExpression(nameof(actual))] string? actualExpression = null,
        [CallerArgumentExpression(nameof(expected))] string? expectedExpression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.EquivalentWithoutGenerator("VerifyEquivalent", actual, expected, actualExpression, expectedExpression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Records a failure in the current <see cref="VerifyScope"/> when <paramref name="actual"/> is
    /// not equivalent to <paramref name="expected"/>, and returns so the caller continues. With no
    /// open scope it throws a <see cref="VerifyException"/> like <c>VerifyEquivalent</c>. The two
    /// compare as in <c>VerifyEquivalent</c>, and the message lists the same differences.
    /// </summary>
    /// <typeparam name="T">The type of the two values.</typeparam>
    /// <param name="actual">The value the code produced.</param>
    /// <param name="expected">The value it should equal member by member.</param>
    /// <param name="actualExpression">The source text of <paramref name="actual"/>. The compiler fills it in.</param>
    /// <param name="expectedExpression">The source text of <paramref name="expected"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void CheckEquivalent<T>(
        T actual,
        T expected,
        [CallerArgumentExpression(nameof(actual))] string? actualExpression = null,
        [CallerArgumentExpression(nameof(expected))] string? expectedExpression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.EquivalentWithoutGenerator("CheckEquivalent", actual, expected, actualExpression, expectedExpression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Records a failure in the current <see cref="VerifyScope"/> when <paramref name="actual"/> is
    /// not equivalent to <paramref name="expected"/>, with the comparison changed by
    /// <paramref name="options"/>, and returns so the caller continues. With no open scope it throws
    /// a <see cref="VerifyException"/>. The generator reads the options from the call and never runs
    /// the member lambdas.
    /// </summary>
    /// <typeparam name="T">The type of the two values.</typeparam>
    /// <param name="actual">The value the code produced.</param>
    /// <param name="expected">The value it should equal member by member.</param>
    /// <param name="options">A lambda that calls <see cref="EquivalenceOptions{T}.Unordered"/> and <see cref="EquivalenceOptions{T}.Ignore"/> on its parameter.</param>
    /// <param name="actualExpression">The source text of <paramref name="actual"/>. The compiler fills it in.</param>
    /// <param name="expectedExpression">The source text of <paramref name="expected"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void CheckEquivalent<T>(
        T actual,
        T expected,
        Func<EquivalenceOptions<T>, EquivalenceOptions<T>> options,
        [CallerArgumentExpression(nameof(actual))] string? actualExpression = null,
        [CallerArgumentExpression(nameof(expected))] string? expectedExpression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.EquivalentWithoutGenerator("CheckEquivalent", actual, expected, actualExpression, expectedExpression, VerifyFailure.FileName(file), line);

    // The two-type overloads take their values as in parameters. When both values have the same
    // type, both overloads take them with an identity conversion, and a by-value parameter beats an
    // in parameter, so the call binds to the overload with one type. Without the in modifier, C# 12
    // reports such a call as ambiguous. A call whose values have different types binds here, even
    // when one converts to the other, because the identity conversion to TActual is better.

    /// <summary>
    /// Throws a <see cref="VerifyException"/> when <paramref name="actual"/> is not equivalent to
    /// <paramref name="expected"/>, a value of another type, such as an anonymous object. With the
    /// generator running, each public field and property of <paramref name="expected"/> compares with
    /// the member of the same name in <paramref name="actual"/>, and the message lists the path of each
    /// member that differs or that <paramref name="actual"/> lacks. Members that only
    /// <paramref name="actual"/> has are not compared. Without the generator, the two compare with
    /// <see cref="object.Equals(object, object)"/>.
    /// </summary>
    /// <remarks>
    /// A call whose two values have the same type binds to <c>VerifyEquivalent&lt;T&gt;</c>. A call whose
    /// values have different types binds here, also when one converts to the other, such as a derived
    /// record and its base record, or an <c>int</c> and a <c>long</c>. The generator then compares
    /// them as the type they convert to. Without the generator, they compare with
    /// <see cref="object.Equals(object, object)"/>, so an <c>int</c> and a <c>long</c> with the same value are not equal.
    /// </remarks>
    /// <typeparam name="TActual">The type of the value the code produced.</typeparam>
    /// <typeparam name="TExpected">The type of the expected value.</typeparam>
    /// <param name="actual">The value the code produced.</param>
    /// <param name="expected">The value whose members it should have.</param>
    /// <param name="actualExpression">The source text of <paramref name="actual"/>. The compiler fills it in.</param>
    /// <param name="expectedExpression">The source text of <paramref name="expected"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void VerifyEquivalent<TActual, TExpected>(
        in TActual actual,
        in TExpected expected,
        [CallerArgumentExpression(nameof(actual))] string? actualExpression = null,
        [CallerArgumentExpression(nameof(expected))] string? expectedExpression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.EquivalentWithoutGenerator<object?>("VerifyEquivalent", actual, expected, actualExpression, expectedExpression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Throws a <see cref="VerifyException"/> when <paramref name="actual"/> is not equivalent to
    /// <paramref name="expected"/>, a value of another type, with the comparison changed by
    /// <paramref name="options"/>. The option lambdas name members of <paramref name="expected"/>.
    /// The generator reads the options from the call and never runs the member lambdas.
    /// </summary>
    /// <remarks>
    /// A call whose two values have the same type binds to <c>VerifyEquivalent&lt;T&gt;</c>. A call whose
    /// values have different types binds here, also when one converts to the other, as the overload
    /// without options describes.
    /// </remarks>
    /// <typeparam name="TActual">The type of the value the code produced.</typeparam>
    /// <typeparam name="TExpected">The type of the expected value.</typeparam>
    /// <param name="actual">The value the code produced.</param>
    /// <param name="expected">The value whose members it should have.</param>
    /// <param name="options">A lambda that calls the methods of <see cref="EquivalenceOptions{T}"/> on its parameter.</param>
    /// <param name="actualExpression">The source text of <paramref name="actual"/>. The compiler fills it in.</param>
    /// <param name="expectedExpression">The source text of <paramref name="expected"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void VerifyEquivalent<TActual, TExpected>(
        in TActual actual,
        in TExpected expected,
        Func<EquivalenceOptions<TExpected>, EquivalenceOptions<TExpected>> options,
        [CallerArgumentExpression(nameof(actual))] string? actualExpression = null,
        [CallerArgumentExpression(nameof(expected))] string? expectedExpression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.EquivalentWithoutGenerator<object?>("VerifyEquivalent", actual, expected, actualExpression, expectedExpression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Records a failure in the current <see cref="VerifyScope"/> when <paramref name="actual"/> is
    /// not equivalent to <paramref name="expected"/>, a value of another type, and returns so the
    /// caller continues. With no open scope it throws a <see cref="VerifyException"/>. The two compare
    /// as in <c>VerifyEquivalent&lt;TActual, TExpected&gt;</c>.
    /// </summary>
    /// <remarks>
    /// A call whose two values have the same type binds to <c>CheckEquivalent&lt;T&gt;</c>. A call whose
    /// values have different types binds here, also when one converts to the other, as
    /// <c>VerifyEquivalent&lt;TActual, TExpected&gt;</c> describes.
    /// </remarks>
    /// <typeparam name="TActual">The type of the value the code produced.</typeparam>
    /// <typeparam name="TExpected">The type of the expected value.</typeparam>
    /// <param name="actual">The value the code produced.</param>
    /// <param name="expected">The value whose members it should have.</param>
    /// <param name="actualExpression">The source text of <paramref name="actual"/>. The compiler fills it in.</param>
    /// <param name="expectedExpression">The source text of <paramref name="expected"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void CheckEquivalent<TActual, TExpected>(
        in TActual actual,
        in TExpected expected,
        [CallerArgumentExpression(nameof(actual))] string? actualExpression = null,
        [CallerArgumentExpression(nameof(expected))] string? expectedExpression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.EquivalentWithoutGenerator<object?>("CheckEquivalent", actual, expected, actualExpression, expectedExpression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Records a failure in the current <see cref="VerifyScope"/> when <paramref name="actual"/> is
    /// not equivalent to <paramref name="expected"/>, a value of another type, with the comparison
    /// changed by <paramref name="options"/>, and returns so the caller continues. With no open scope
    /// it throws a <see cref="VerifyException"/>.
    /// </summary>
    /// <remarks>
    /// A call whose two values have the same type binds to <c>CheckEquivalent&lt;T&gt;</c>. A call whose
    /// values have different types binds here, also when one converts to the other, as
    /// <c>VerifyEquivalent&lt;TActual, TExpected&gt;</c> describes.
    /// </remarks>
    /// <typeparam name="TActual">The type of the value the code produced.</typeparam>
    /// <typeparam name="TExpected">The type of the expected value.</typeparam>
    /// <param name="actual">The value the code produced.</param>
    /// <param name="expected">The value whose members it should have.</param>
    /// <param name="options">A lambda that calls the methods of <see cref="EquivalenceOptions{T}"/> on its parameter.</param>
    /// <param name="actualExpression">The source text of <paramref name="actual"/>. The compiler fills it in.</param>
    /// <param name="expectedExpression">The source text of <paramref name="expected"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static void CheckEquivalent<TActual, TExpected>(
        in TActual actual,
        in TExpected expected,
        Func<EquivalenceOptions<TExpected>, EquivalenceOptions<TExpected>> options,
        [CallerArgumentExpression(nameof(actual))] string? actualExpression = null,
        [CallerArgumentExpression(nameof(expected))] string? expectedExpression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        VerifyFailure.EquivalentWithoutGenerator<object?>("CheckEquivalent", actual, expected, actualExpression, expectedExpression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Compares <paramref name="actual"/> with the reviewed file
    /// <c>Snapshots/{Test}.verified.txt</c> in the test project, and throws a
    /// <see cref="VerifyException"/> when the file is missing or differs. The failure writes the text
    /// to <c>{Test}.received.txt</c> next to it, names both files and shows the lines that differ. Line
    /// endings and a final line break do not count.
    /// </summary>
    /// <remarks>
    /// <c>{Test}</c> is <see cref="SnapshotSettings.CurrentTestName"/> when it gives a name, as it does
    /// under VerificationGlue.Tests with the row's values, and the calling file's name and member
    /// otherwise. <paramref name="name"/> follows it. Approve a reviewed change by renaming the received
    /// file to the verified file, or by running the tests with
    /// <c>VERIFICATIONGLUE_ACCEPT_SNAPSHOTS=1</c>. No call writes a verified file without that
    /// variable, and none does while a CI variable is set.
    /// </remarks>
    /// <param name="actual">The text the code produced, such as generated code or serialized output.</param>
    /// <param name="name">
    /// The name of this snapshot within its test, or null. Give each snapshot of one test its own
    /// name. In a test framework that does not set <see cref="SnapshotSettings.CurrentTestName"/>,
    /// include the row's values for a test with rows.
    /// </param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="member">The member that calls. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <exception cref="InvalidOperationException">The test project's directory is unknown. <see cref="SnapshotSettings.ProjectDirectoryKey"/> says where it comes from.</exception>
    public static void VerifySnapshot(
        string actual,
        string? name = null,
        [CallerFilePath] string? file = null,
        [CallerMemberName] string? member = null,
        [CallerLineNumber] int line = 0) =>
        Snapshots.Compare("VerifySnapshot", actual, null, name, file, member, line);

    /// <summary>
    /// Compares <paramref name="actual"/>, prepared by <paramref name="options"/>, with its reviewed
    /// file in the test project, and throws a <see cref="VerifyException"/> when the file is missing or
    /// differs. The failure writes the received file, names both files and shows the lines that differ.
    /// </summary>
    /// <param name="actual">The text the code produced.</param>
    /// <param name="options">A lambda that calls the methods of <see cref="SnapshotOptions"/>, such as <c>options =&gt; options.Json().ScrubGuids()</c>.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="member">The member that calls. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <exception cref="InvalidOperationException">The test project's directory is unknown.</exception>
    public static void VerifySnapshot(
        string actual,
        Func<SnapshotOptions, SnapshotOptions> options,
        [CallerFilePath] string? file = null,
        [CallerMemberName] string? member = null,
        [CallerLineNumber] int line = 0) =>
        Snapshots.Compare("VerifySnapshot", actual, options, null, file, member, line);

    /// <summary>
    /// Compares <paramref name="actual"/> with its reviewed file like <c>VerifySnapshot</c>, and records
    /// a failure in the current <see cref="VerifyScope"/> so the caller continues. With no open scope it
    /// throws a <see cref="VerifyException"/>. Several calls in one scope write each received file.
    /// </summary>
    /// <param name="actual">The text the code produced.</param>
    /// <param name="name">The name of this snapshot within its test, or null.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="member">The member that calls. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <exception cref="InvalidOperationException">The test project's directory is unknown.</exception>
    public static void CheckSnapshot(
        string actual,
        string? name = null,
        [CallerFilePath] string? file = null,
        [CallerMemberName] string? member = null,
        [CallerLineNumber] int line = 0) =>
        Snapshots.Compare("CheckSnapshot", actual, null, name, file, member, line);

    /// <summary>
    /// Compares <paramref name="actual"/>, prepared by <paramref name="options"/>, with its reviewed
    /// file like <c>VerifySnapshot</c>, and records a failure in the current <see cref="VerifyScope"/>
    /// so the caller continues. With no open scope it throws a <see cref="VerifyException"/>.
    /// </summary>
    /// <param name="actual">The text the code produced.</param>
    /// <param name="options">A lambda that calls the methods of <see cref="SnapshotOptions"/>.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="member">The member that calls. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <exception cref="InvalidOperationException">The test project's directory is unknown.</exception>
    public static void CheckSnapshot(
        string actual,
        Func<SnapshotOptions, SnapshotOptions> options,
        [CallerFilePath] string? file = null,
        [CallerMemberName] string? member = null,
        [CallerLineNumber] int line = 0) =>
        Snapshots.Compare("CheckSnapshot", actual, options, null, file, member, line);

    /// <summary>
    /// Throws a <see cref="VerifyException"/> with <paramref name="message"/> and the file and line of
    /// the call.
    /// </summary>
    /// <remarks>
    /// It throws inside a <see cref="VerifyScope"/> too. Without the generator the failure names the
    /// file without its directory. With the generator it names the path from the project directory,
    /// as the other calls do. Write <c>throw Fail("...")</c> to end a method that returns a value.
    /// </remarks>
    /// <param name="message">The reason the test fails.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    /// <returns>Never returns. The return type lets a caller write <c>throw Fail("...")</c>.</returns>
    [DoesNotReturn]
    public static VerifyException Fail(
        string message,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0) =>
        throw VerifyFailure.Fail(message, VerifyFailure.FileName(file), line);

    /// <summary>Returns <paramref name="value"/> when it is not null, and throws a <see cref="VerifyException"/> when it is.</summary>
    /// <remarks>It throws inside a <see cref="VerifyScope"/> too, because a failure has no value to return.</remarks>
    /// <typeparam name="T">The reference type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="expression">The source text of <paramref name="value"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static T NotNull<T>(
        [NotNull] T? value,
        [CallerArgumentExpression(nameof(value))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
        where T : class =>
        VerifyFailure.NotNull(value, expression, VerifyFailure.FileName(file), line);

    /// <summary>Returns the value of <paramref name="value"/> when it has one, and throws a <see cref="VerifyException"/> when it is null.</summary>
    /// <remarks>It throws inside a <see cref="VerifyScope"/> too, because a failure has no value to return.</remarks>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="expression">The source text of <paramref name="value"/>. The compiler fills it in.</param>
    /// <param name="file">The file of the call. The compiler fills it in.</param>
    /// <param name="line">The line of the call. The compiler fills it in.</param>
    public static T NotNull<T>(
        [NotNull] T? value,
        [CallerArgumentExpression(nameof(value))] string? expression = null,
        [CallerFilePath] string? file = null,
        [CallerLineNumber] int line = 0)
        where T : struct =>
        VerifyFailure.NotNull(value, expression, VerifyFailure.FileName(file), line);

    /// <summary>
    /// Returns the bytes that <paramref name="body"/> allocates on the calling thread. Compare the
    /// result in a check: <c>Verify(Allocated(() =&gt; parser.Parse(input)) == 0);</c>
    /// </summary>
    /// <remarks>
    /// It calls <paramref name="body"/> once to warm up and then measures it
    /// <see cref="AllocatedRuns"/> times. It returns the smallest of those runs. It reads the thread's
    /// own counter, so other threads that allocate at the same time do not change the result. The
    /// count misses what <paramref name="body"/> allocates on another thread, and it is wrong for code
    /// that awaits, because the code can resume on another thread.
    /// </remarks>
    /// <param name="body">The sync code to measure. It runs <see cref="AllocatedRuns"/> + 1 times.</param>
    /// <returns>The bytes allocated by the run that allocated least.</returns>
    public static long Allocated(Action body)
    {
        ArgumentNullException.ThrowIfNull(body);

        body();
        var least = long.MaxValue;
        for (var run = 0; run < AllocatedRuns; run++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            body();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            if (bytes < least)
            {
                least = bytes;
            }
        }

        return least;
    }

    /// <summary>The number of measured runs of <see cref="Allocated(Action)"/> and <see cref="AllocatedAsync(Func{Task})"/>, after the warm-up call.</summary>
    public const int AllocatedRuns = 3;

    /// <summary>
    /// Returns the bytes that the async flow of <paramref name="body"/> allocates, on every thread it
    /// runs on. Compare the result in a check: <c>Verify(await AllocatedAsync(() =&gt; client.SendAsync(request)) == 0);</c>
    /// </summary>
    /// <remarks>
    /// It calls <paramref name="body"/> once to warm up and then measures it <see cref="AllocatedRuns"/>
    /// times, one run after the other. It returns the smallest of those runs. It counts what a thread
    /// allocates while that thread runs with the execution context of <paramref name="body"/>: the
    /// synchronous part, each continuation after an await, and work such as <c>Task.Run</c> that
    /// carries the execution context. Other flows that run at the same time, including other calls of
    /// <c>AllocatedAsync</c>, do not change the result. The count misses work that does not carry the
    /// execution context, such as <c>ThreadPool.UnsafeQueueUserWorkItem</c> or a callback inside
    /// <c>ExecutionContext.SuppressFlow</c>. It includes the bytes the runtime allocates to suspend
    /// an async method, so code that awaits a task that is not yet complete counts more than
    /// the same code when the task is complete.
    /// </remarks>
    /// <param name="body">The async code to measure. It runs <see cref="AllocatedRuns"/> + 1 times.</param>
    /// <returns>The bytes allocated by the run that allocated least.</returns>
    /// <exception cref="InvalidOperationException">
    /// The execution context does not flow where <c>AllocatedAsync</c> is called, or work that
    /// <paramref name="body"/> started still runs in its flow <see cref="AllocatedAsyncWaitSeconds"/>
    /// seconds after the body's task completed.
    /// </exception>
    public static async Task<long> AllocatedAsync(Func<Task> body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var limit = TimeSpan.FromSeconds(AllocatedAsyncWaitSeconds);
        await AllocationFlow.MeasureAsync(body, limit).ConfigureAwait(false);
        var least = long.MaxValue;
        for (var run = 0; run < AllocatedRuns; run++)
        {
            var bytes = await AllocationFlow.MeasureAsync(body, limit).ConfigureAwait(false);
            if (bytes < least)
            {
                least = bytes;
            }
        }

        return least;
    }

    /// <summary>
    /// How long <see cref="AllocatedAsync(Func{Task})"/> waits, after the body's task completes, for
    /// each thread to leave the body's flow before it fails.
    /// </summary>
    public const int AllocatedAsyncWaitSeconds = 5;

    /// <summary>
    /// Subscribes to an <see cref="EventHandler{TEventArgs}"/> event of a real object and records each
    /// raise until the monitor is disposed:
    /// <c>using var placed = MonitorEvent&lt;OrderPlaced&gt;(h =&gt; shop.OrderPlaced += h, h =&gt; shop.OrderPlaced -= h);</c>
    /// </summary>
    /// <remarks>
    /// The failures of the monitor's checks name the event by the text before <c>+=</c> in
    /// <paramref name="subscribe"/>. Dispose the monitor with <c>using</c>, so the handler is removed
    /// also when a check throws.
    /// </remarks>
    /// <typeparam name="TArgs">The type of the event's arguments.</typeparam>
    /// <param name="subscribe">A lambda that adds the handler, such as <c>h =&gt; shop.OrderPlaced += h</c>.</param>
    /// <param name="unsubscribe">A lambda that removes the handler, such as <c>h =&gt; shop.OrderPlaced -= h</c>.</param>
    /// <param name="subscribeExpression">The source text of <paramref name="subscribe"/>. The compiler fills it in.</param>
    /// <param name="unsubscribeExpression">The source text of <paramref name="unsubscribe"/>. The compiler fills it in.</param>
    /// <exception cref="ArgumentException"><paramref name="unsubscribe"/> adds the handler with <c>+=</c>.</exception>
    public static EventMonitor<TArgs> MonitorEvent<TArgs>(
        Action<EventHandler<TArgs>> subscribe,
        Action<EventHandler<TArgs>> unsubscribe,
        [CallerArgumentExpression(nameof(subscribe))] string? subscribeExpression = null,
        [CallerArgumentExpression(nameof(unsubscribe))] string? unsubscribeExpression = null) =>
        EventMonitor<TArgs>.Start(static deliver => deliver, subscribe, unsubscribe, subscribeExpression, unsubscribeExpression);

    /// <summary>
    /// Subscribes to an <see cref="EventHandler"/> event of a real object and records each raise
    /// until the monitor is disposed:
    /// <c>using var cleared = MonitorEvent(h =&gt; cart.Cleared += h, h =&gt; cart.Cleared -= h);</c>
    /// </summary>
    /// <param name="subscribe">A lambda that adds the handler, such as <c>h =&gt; cart.Cleared += h</c>.</param>
    /// <param name="unsubscribe">A lambda that removes the handler, such as <c>h =&gt; cart.Cleared -= h</c>.</param>
    /// <param name="subscribeExpression">The source text of <paramref name="subscribe"/>. The compiler fills it in.</param>
    /// <param name="unsubscribeExpression">The source text of <paramref name="unsubscribe"/>. The compiler fills it in.</param>
    /// <exception cref="ArgumentException"><paramref name="unsubscribe"/> adds the handler with <c>+=</c>.</exception>
    public static EventMonitor<EventArgs> MonitorEvent(
        Action<EventHandler> subscribe,
        Action<EventHandler> unsubscribe,
        [CallerArgumentExpression(nameof(subscribe))] string? subscribeExpression = null,
        [CallerArgumentExpression(nameof(unsubscribe))] string? unsubscribeExpression = null) =>
        EventMonitor<EventArgs>.Start(static deliver => new EventHandler(deliver), subscribe, unsubscribe, subscribeExpression, unsubscribeExpression);

    /// <summary>
    /// Subscribes to an <see cref="INotifyPropertyChanged.PropertyChanged"/> event and records each
    /// raise until the monitor is disposed:
    /// <c>using var changed = MonitorEvent(h =&gt; order.PropertyChanged += h, h =&gt; order.PropertyChanged -= h);</c>
    /// </summary>
    /// <param name="subscribe">A lambda that adds the handler, such as <c>h =&gt; order.PropertyChanged += h</c>.</param>
    /// <param name="unsubscribe">A lambda that removes the handler, such as <c>h =&gt; order.PropertyChanged -= h</c>.</param>
    /// <param name="subscribeExpression">The source text of <paramref name="subscribe"/>. The compiler fills it in.</param>
    /// <param name="unsubscribeExpression">The source text of <paramref name="unsubscribe"/>. The compiler fills it in.</param>
    /// <exception cref="ArgumentException"><paramref name="unsubscribe"/> adds the handler with <c>+=</c>.</exception>
    public static EventMonitor<PropertyChangedEventArgs> MonitorEvent(
        Action<PropertyChangedEventHandler> subscribe,
        Action<PropertyChangedEventHandler> unsubscribe,
        [CallerArgumentExpression(nameof(subscribe))] string? subscribeExpression = null,
        [CallerArgumentExpression(nameof(unsubscribe))] string? unsubscribeExpression = null) =>
        EventMonitor<PropertyChangedEventArgs>.Start(static deliver => new PropertyChangedEventHandler(deliver), subscribe, unsubscribe, subscribeExpression, unsubscribeExpression);

    /// <summary>
    /// Subscribes to an event of any delegate type and records each raise until the monitor is
    /// disposed. <paramref name="adapt"/> turns the monitor's handler into a <typeparamref name="THandler"/>:
    /// <c>MonitorEvent&lt;Action&lt;decimal&gt;, decimal&gt;(deliver =&gt; price =&gt; deliver(null, price), h =&gt; quote.PriceChanged += h, h =&gt; quote.PriceChanged -= h)</c>
    /// </summary>
    /// <remarks>
    /// <paramref name="adapt"/> runs once, and the same handler goes to <paramref name="subscribe"/>
    /// and <paramref name="unsubscribe"/>. Pass a tuple as <typeparamref name="TArgs"/> for an event with
    /// more than one argument, and null as the sender for an event without one.
    /// </remarks>
    /// <typeparam name="THandler">The delegate type of the event.</typeparam>
    /// <typeparam name="TArgs">The type the monitor records for each raise.</typeparam>
    /// <param name="adapt">A lambda that returns a <typeparamref name="THandler"/> that calls the handler it is given.</param>
    /// <param name="subscribe">A lambda that adds the handler, such as <c>h =&gt; quote.PriceChanged += h</c>.</param>
    /// <param name="unsubscribe">A lambda that removes the handler, such as <c>h =&gt; quote.PriceChanged -= h</c>.</param>
    /// <param name="subscribeExpression">The source text of <paramref name="subscribe"/>. The compiler fills it in.</param>
    /// <param name="unsubscribeExpression">The source text of <paramref name="unsubscribe"/>. The compiler fills it in.</param>
    /// <exception cref="ArgumentException"><paramref name="unsubscribe"/> adds the handler with <c>+=</c>, or <paramref name="adapt"/> returns null.</exception>
    public static EventMonitor<TArgs> MonitorEvent<THandler, TArgs>(
        Func<EventHandler<TArgs>, THandler> adapt,
        Action<THandler> subscribe,
        Action<THandler> unsubscribe,
        [CallerArgumentExpression(nameof(subscribe))] string? subscribeExpression = null,
        [CallerArgumentExpression(nameof(unsubscribe))] string? unsubscribeExpression = null)
        where THandler : Delegate =>
        EventMonitor<TArgs>.Start(adapt, subscribe, unsubscribe, subscribeExpression, unsubscribeExpression);
}
