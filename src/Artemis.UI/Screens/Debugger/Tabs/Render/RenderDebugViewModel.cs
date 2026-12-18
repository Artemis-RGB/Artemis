using System;
using System.Diagnostics;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Runtime.InteropServices;
using System.Threading;
using Artemis.Core;
using Artemis.Core.Services;
using Artemis.UI.Shared;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using PropertyChanged.SourceGenerator;
using ReactiveUI;
using SkiaSharp;

namespace Artemis.UI.Screens.Debugger.Render;

public partial class RenderDebugViewModel : ActivatableViewModelBase
{
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(30);

    private readonly IRenderService _renderService;
    [Notify] private double _currentFps;
    [Notify] private Bitmap? _currentFrame;
    [Notify] private string? _renderer;
    [Notify] private int _renderHeight;
    [Notify] private int _renderWidth;

    // Written on the render thread while no frame is pending, read on the UI thread while one is
    private byte[] _pixels = [];
    private SKImageInfo _pixelInfo;
    private int _rowBytes;
    private int _framePending;
    private long _lastCopy;

    // UI thread only. Two bitmaps so the image sees a new source every frame and redraws
    private bool _isActive;
    private WriteableBitmap? _frontBitmap;
    private WriteableBitmap? _backBitmap;

    public RenderDebugViewModel(IRenderService renderService)
    {
        _renderService = renderService;

        DisplayName = "Rendering";

        this.WhenActivated(disposables =>
        {
            HandleActivation();
            Disposable.Create(HandleDeactivation).DisposeWith(disposables);
        });
    }

    private void HandleActivation()
    {
        Renderer = _renderService.GraphicsContext?.GetType().Name ?? "Software";
        _isActive = true;
        _renderService.FrameRendered += RenderServiceOnFrameRendered;
    }

    private void HandleDeactivation()
    {
        _renderService.FrameRendered -= RenderServiceOnFrameRendered;
        _isActive = false;

        CurrentFrame = null;
        _frontBitmap?.Dispose();
        _backBitmap?.Dispose();
        _frontBitmap = null;
        _backBitmap = null;
    }

    private void RenderServiceOnFrameRendered(object? sender, FrameRenderedEventArgs e)
    {
        // Render thread: copy the frame at most every FrameInterval, and only once the UI thread has shown the last copy
        long now = Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(_lastCopy, now) < FrameInterval)
            return;
        if (Interlocked.CompareExchange(ref _framePending, 1, 0) != 0)
            return;

        ReadOnlySpan<byte> pixels = e.Pixels;
        if (pixels.IsEmpty)
        {
            Volatile.Write(ref _framePending, 0);
            return;
        }

        _lastCopy = now;
        if (_pixels.Length != pixels.Length)
            _pixels = new byte[pixels.Length];
        pixels.CopyTo(_pixels);
        _pixelInfo = e.ImageInfo;
        _rowBytes = e.RowBytes;

        Dispatcher.UIThread.Post(ShowFrame, DispatcherPriority.Background);
    }

    private void ShowFrame()
    {
        try
        {
            if (!_isActive)
                return;

            CurrentFps = _renderService.FrameRate;
            RenderWidth = _pixelInfo.Width;
            RenderHeight = _pixelInfo.Height;

            WriteableBitmap bitmap = GetBackBitmap(_pixelInfo.Width, _pixelInfo.Height);
            using (ILockedFramebuffer framebuffer = bitmap.Lock())
            {
                int rowLength = _pixelInfo.Width * _pixelInfo.BytesPerPixel;
                for (int y = 0; y < _pixelInfo.Height; y++)
                    Marshal.Copy(_pixels, y * _rowBytes, framebuffer.Address + y * framebuffer.RowBytes, rowLength);
            }

            _backBitmap = _frontBitmap;
            _frontBitmap = bitmap;
            CurrentFrame = bitmap;
        }
        finally
        {
            Volatile.Write(ref _framePending, 0);
        }
    }

    private WriteableBitmap GetBackBitmap(int width, int height)
    {
        if (_backBitmap != null && _backBitmap.PixelSize.Width == width && _backBitmap.PixelSize.Height == height)
            return _backBitmap;

        _backBitmap?.Dispose();
        _backBitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        return _backBitmap;
    }
}
