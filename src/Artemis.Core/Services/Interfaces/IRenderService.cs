using System;
using System.Collections.Generic;
using Artemis.Core.SkiaSharp;
using RGB.NET.Core;
using SkiaSharp;

namespace Artemis.Core.Services;

/// <summary>
///     Represents a service that manages the render loop and renderers.
/// </summary>
public interface IRenderService : IArtemisService
{
    /// <summary>
    ///     Gets the graphics context to be used for rendering
    /// </summary>
    IManagedGraphicsContext? GraphicsContext { get; }

    /// <summary>
    ///     Gets the RGB surface to which is being rendered.
    /// </summary>
    RGBSurface Surface { get; }

    /// <summary>
    ///     Gets or sets a boolean indicating whether rendering is paused.
    /// </summary>
    bool IsPaused { get; set; }
    
    /// <summary>
    ///     Gets the time Artemis took for the last frame: updating and drawing modules and profiles, and sampling the LED
    ///     colors from the canvas
    /// </summary>
    TimeSpan RenderTime { get; }

    /// <summary>
    ///     Gets the time the last whole frame took: <see cref="RenderTime" /> plus RGB.NET's color correction and handing the
    ///     colors to the devices
    /// </summary>
    TimeSpan FrameTime { get; }

    /// <summary>
    ///     Gets the number of frames skipped since rendering started because frames took longer than the target frame rate
    ///     allows
    /// </summary>
    long SkippedFrames { get; }

    /// <summary>
    ///     The amount of frames rendered each second
    /// </summary>
    public int FrameRate { get; }
    
    /// <summary>
    ///     Initializes the render service and starts rendering.
    /// </summary>
    void Initialize();

    /// <summary>
    ///     Shows a color on the given LEDs on top of whatever is rendered, until the returned object is disposed. Use it to
    ///     highlight devices, for example while identifying them.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The color is applied to the LED colors after they're sampled from the canvas, so it doesn't show up on the
    ///         canvas itself. A translucent color is blended over the rendered color. When several overlays cover the same
    ///         LED, the most recently added one is on top.
    ///     </para>
    ///     <para>Overlays are only shown in frames that are rendered, so not while rendering is paused.</para>
    /// </remarks>
    /// <param name="leds">The LEDs to show the color on</param>
    /// <param name="color">The color to show</param>
    /// <returns>An object that removes the overlay again when disposed</returns>
    IDisposable AddOverlay(IEnumerable<ArtemisLed> leds, SKColor color);
    
    /// <summary>
    ///     Occurs whenever a frame is rendering, after modules have rendered
    /// </summary>
    event EventHandler<FrameRenderingEventArgs> FrameRendering;

    /// <summary>
    ///     Occurs on the render thread whenever a frame is finished rendering and the LED colors were sampled from it
    /// </summary>
    event EventHandler<FrameRenderedEventArgs> FrameRendered;
}