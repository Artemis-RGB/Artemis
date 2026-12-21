namespace Artemis.Core.Tests.Infrastructure;

/// <summary>
///     Waits for things RGB.NET does on its own threads, like a simulated device showing up
/// </summary>
public static class Wait
{
    /// <summary>
    ///     Polls <paramref name="get" /> until it returns a value or the timeout passed.
    /// </summary>
    /// <returns>The value, or <see langword="null" /> if the timeout passed first</returns>
    public static T? Until<T>(Func<T?> get, TimeSpan timeout) where T : class
    {
        DateTime end = DateTime.UtcNow + timeout;
        while (true)
        {
            T? value = get();
            if (value != null || DateTime.UtcNow >= end)
                return value;

            Thread.Sleep(5);
        }
    }

    /// <summary>
    ///     Polls <paramref name="condition" /> until it is met or the timeout passed.
    /// </summary>
    /// <returns>Whether the condition was met</returns>
    public static bool Until(Func<bool> condition, TimeSpan timeout)
    {
        return Until(() => condition() ? new object() : null, timeout) != null;
    }
}
