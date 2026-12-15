using System;
using RGB.NET.Core;

namespace Artemis.Core;

internal class ScaleColorCorrection : IColorCorrection
{
    private readonly ArtemisDevice _device;

    public ScaleColorCorrection(ArtemisDevice device)
    {
        _device = device;
    }

    public void Apply(in ColorCorrectionContext context, Span<Color> colors)
    {
        float red = _device.RedScale;
        float green = _device.GreenScale;
        float blue = _device.BlueScale;
        for (int i = 0; i < colors.Length; i++)
            colors[i] = colors[i].MultiplyRgb(red, green, blue);
    }
}