using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Serilog;

namespace Artemis.Core.Services.Core;

/// <summary>
///     Runs the work of the device service one item at a time, in the order it was posted, on a thread pool thread. The
///     device service changes its device lists and raises its events from here, never on a thread of RGB.NET or of the UI.
/// </summary>
internal sealed class DeviceWorker : IDisposable
{
    // Set while a work item runs and carried into work the item starts, like Task.Run or an awaited continuation. That work
    // can't wait for the worker, the item may be waiting for it
    private static readonly AsyncLocal<DeviceWorker?> FlowingFrom = new();

    private readonly ILogger _logger;
    private readonly Channel<WorkItem> _channel = Channel.CreateUnbounded<WorkItem>(new UnboundedChannelOptions {SingleReader = true});
    private int _workerThreadId = -1;

    public DeviceWorker(ILogger logger)
    {
        _logger = logger;
        Task.Run(ProcessAsync);
    }

    /// <summary>
    ///     Gets whether the calling thread is currently running a work item
    /// </summary>
    public bool IsOnWorkerThread => Volatile.Read(ref _workerThreadId) == Environment.CurrentManagedThreadId;

    /// <summary>
    ///     Queues the action and returns right away. An exception the action throws is logged.
    /// </summary>
    public void Post(Action action)
    {
        if (!_channel.Writer.TryWrite(new WorkItem(action, null)))
            _logger.Warning("The device worker is disposed, dropping work");
    }

    /// <summary>
    ///     Runs the action on the worker and waits for it, rethrowing its exception.
    ///     <list type="bullet">
    ///         <item>On the worker thread it runs right away, a work item can call it.</item>
    ///         <item>
    ///             From work a work item started on another thread, the action is only posted. Waiting there could wait for
    ///             a work item that is waiting for that work. An exception is then logged instead.
    ///         </item>
    ///     </list>
    /// </summary>
    public void Run(Action action)
    {
        if (IsOnWorkerThread)
        {
            action();
            return;
        }

        if (FlowingFrom.Value == this)
        {
            Post(action);
            return;
        }

        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_channel.Writer.TryWrite(new WorkItem(action, completion)))
            throw new ObjectDisposedException(nameof(DeviceWorker));
        completion.Task.GetAwaiter().GetResult();
    }

    /// <summary>
    ///     Returns a task that completes once everything posted so far has run.
    ///     <para>Awaiting it on the worker would never finish, it can only finish after the current work item.</para>
    /// </summary>
    public Task WhenIdleAsync()
    {
        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        return _channel.Writer.TryWrite(new WorkItem(null, completion)) ? completion.Task : Task.CompletedTask;
    }

    /// <summary>
    ///     Stops taking work. Work already queued still runs.
    /// </summary>
    public void Dispose()
    {
        _channel.Writer.TryComplete();
    }

    private async Task ProcessAsync()
    {
        // The channel never continues a read on the writing thread, so posting from an RGB.NET thread never runs work there
        await foreach (WorkItem item in _channel.Reader.ReadAllAsync())
        {
            Volatile.Write(ref _workerThreadId, Environment.CurrentManagedThreadId);
            FlowingFrom.Value = this;
            try
            {
                item.Action?.Invoke();
                item.Completion?.TrySetResult();
            }
            catch (Exception e)
            {
                if (item.Completion != null)
                    item.Completion.TrySetException(e);
                else
                    _logger.Error(e, "Device work failed");
            }
            finally
            {
                FlowingFrom.Value = null;
                Volatile.Write(ref _workerThreadId, -1);
            }
        }
    }

    private readonly record struct WorkItem(Action? Action, TaskCompletionSource? Completion);
}
