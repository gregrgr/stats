namespace Stats.Core.Models;

public enum ScaleMode
{
    None,
    Linear,
    Square,
    Cube,
    Logarithmic,
    Fixed
}

public static class ScaleMath
{
    public static double ScaleValue(
        ScaleMode scale,
        double value,
        double maxValue,
        double zeroValue,
        double maxHeight,
        double fixedLimit)
    {
        if (!double.IsFinite(value)) value = 0;
        if (!double.IsFinite(maxValue)) maxValue = 1;
        if (zeroValue <= 0) zeroValue = 0.01;

        var v = value;
        if (scale == ScaleMode.None && v > 1 && maxValue > 0)
        {
            v /= maxValue;
        }

        var localMax = maxValue;
        var y = v * maxHeight;

        switch (scale)
        {
            case ScaleMode.Square:
                if (v > 0) v = Math.Sqrt(v);
                if (localMax > 0) localMax = Math.Sqrt(maxValue);
                break;
            case ScaleMode.Cube:
                if (v > 0) v = Math.Cbrt(v);
                if (localMax > 0) localMax = Math.Cbrt(maxValue);
                break;
            case ScaleMode.Logarithmic:
                v = v > zeroValue ? Math.Log(v / zeroValue) : 0;
                localMax = localMax > zeroValue ? Math.Log(localMax / zeroValue) : 1;
                break;
            case ScaleMode.Fixed:
                if (fixedLimit <= 0) fixedLimit = 1;
                if (v > fixedLimit) v = fixedLimit;
                localMax = fixedLimit;
                break;
        }

        if (v < 0) v = 0;
        if (localMax <= 0) localMax = 1;

        if (scale != ScaleMode.None)
        {
            y = (maxHeight * v) / localMax;
        }

        return Math.Clamp(y, 0, maxHeight);
    }
}
