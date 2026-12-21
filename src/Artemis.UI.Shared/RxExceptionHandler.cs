using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using ReactiveUI.Builder;

namespace Artemis.UI.Shared;

/// <summary>
///     ReactiveUI's default exception handler, which receives exceptions that ReactiveUI could not pass anywhere else,
///     for example from a command nobody subscribed to the thrown exceptions of.
///     <para>
///         ReactiveUI takes its default exception handler once, when it is built, and does not allow replacing it later.
///         This handler is given to ReactiveUI when the app starts and forwards to <see cref="Target" />, which can be
///         replaced at any time, by the bootstrapper once the UI can show exceptions and by tests.
///     </para>
/// </summary>
public sealed class RxExceptionHandler : IObserver<Exception>
{
    private static int _installed;

    private RxExceptionHandler()
    {
    }

    /// <summary>
    ///     Gets the handler that is given to ReactiveUI.
    /// </summary>
    public static RxExceptionHandler Instance { get; } = new();

    /// <summary>
    ///     Gets or sets the observer exceptions are forwarded to. While this is <see langword="null" /> exceptions are
    ///     rethrown, which is what ReactiveUI does without a handler.
    /// </summary>
    public IObserver<Exception>? Target { get; set; }

    /// <summary>
    ///     Builds ReactiveUI with this handler if it hasn't been built yet. The app builds ReactiveUI with this handler at
    ///     startup, this is meant for code running without the app, such as tests.
    /// </summary>
    public static void EnsureInstalled()
    {
        if (Interlocked.Exchange(ref _installed, 1) == 1)
            return;
        RxAppBuilder.CreateReactiveUIBuilder().WithExceptionHandler(Instance).WithCoreServices().BuildApp();
    }

    /// <inheritdoc />
    public void OnNext(Exception value)
    {
        if (Target != null)
            Target.OnNext(value);
        else
            ExceptionDispatchInfo.Throw(value);
    }

    /// <inheritdoc />
    public void OnError(Exception error)
    {
        OnNext(error);
    }

    /// <inheritdoc />
    public void OnCompleted()
    {
    }
}
