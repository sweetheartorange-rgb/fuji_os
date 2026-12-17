namespace FujiOS.Shell.Converters;

using FujiOS.Core.Interfaces;
using FujiOS.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using System;

/// <summary>
/// Boolean to Visibility converter
/// </summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is bool b)
        {
            var invert = parameter?.ToString()?.Equals("invert", StringComparison.OrdinalIgnoreCase) == true;
            return (b ^ invert) ? Visibility.Visible : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        if (value is Visibility v)
        {
            var invert = parameter?.ToString()?.Equals("invert", StringComparison.OrdinalIgnoreCase) == true;
            return (v == Visibility.Visible) ^ invert;
        }
        return false;
    }
}

/// <summary>
/// Inverse Boolean to Visibility
/// </summary>
public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is bool b)
            return b ? Visibility.Collapsed : Visibility.Visible;
        return Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        if (value is Visibility v)
            return v != Visibility.Visible;
        return true;
    }
}

/// <summary>
/// ConnectionState to Color
/// </summary>
public sealed class ConnectionStateToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is ConnectionState state)
        {
            return state switch
            {
                ConnectionState.Connected => "#00E676",      // Green
                ConnectionState.Connecting => "#FFD600",     // Yellow
                ConnectionState.Reconnecting => "#FF9100",   // Orange
                ConnectionState.Error => "#FF1744",          // Red
                _ => "#757575",                              // Gray
            };
        }
        return "#757575";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

/// <summary>
/// SignalQuality to Color
/// </summary>
public sealed class SignalQualityToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is SignalQuality quality)
        {
            return quality switch
            {
                SignalQuality.Good => "#00E676",
                SignalQuality.Stale => "#FFD600",
                SignalQuality.Substitute => "#FF9100",
                SignalQuality.Invalid => "#FF1744",
                SignalQuality.Unavailable => "#757575",
                _ => "#757575",
            };
        }
        return "#757575";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

/// <summary>
/// Double to Percentage String
/// </summary>
public sealed class DoubleToPercentageConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is double d)
            return $"{d * 100:F0}%";
        if (value is float f)
            return $"{f * 100:F0}%";
        return "0%";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

/// <summary>
/// CanFrame to Display String
/// </summary>
public sealed class CanFrameToStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is CanFrame frame)
            return frame.ToString();
        return string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

/// <summary>
/// J1939Signal to Formatted Value
/// </summary>
public sealed class J1939SignalToValueConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is J1939Signal signal)
        {
            var format = parameter?.ToString() ?? "F1";
            return signal.PhysicalValue.ToString(format) + " " + signal.Unit;
        }
        return string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

/// <summary>
/// Signal Quality to Icon
/// </summary>
public sealed class SignalQualityToIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is SignalQuality quality)
        {
            return quality switch
            {
                SignalQuality.Good => "\uE73E",      // Checkmark
                SignalQuality.Stale => "\uE7BA",     // Clock
                SignalQuality.Substitute => "\uE783", // Warning
                SignalQuality.Invalid => "\uE7BA",    // Error
                SignalQuality.Unavailable => "\uE73E", // Blocked
                _ => "\uE73E",
            };
        }
        return "\uE73E";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

/// <summary>
/// Battery Percentage to Color
/// </summary>
public sealed class BatteryToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is double pct)
        {
            if (pct >= 80) return "#00E676";
            if (pct >= 50) return "#FFD600";
            if (pct >= 20) return "#FF9100";
            return "#FF1744";
        }
        return "#757575";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

/// <summary>
/// Battery Percentage to Icon
/// </summary>
public sealed class BatteryToIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is double pct)
        {
            if (pct >= 95) return "\uEB00";        // Full
            if (pct >= 75) return "\uEB01";        // 3/4
            if (pct >= 50) return "\uEB02";        // Half
            if (pct >= 25) return "\uEB03";        // 1/4
            if (pct > 0) return "\uEB04";          // Low
            return "\uEB05";                       // Empty
        }
        return "\uEB00";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

/// <summary>
/// Temperature to Color (Coolant/Engine)
/// </summary>
public sealed class TemperatureToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is double temp)
        {
            if (temp < 40) return "#2979FF";       // Cold - Blue
            if (temp < 80) return "#00E676";       // Normal - Green
            if (temp < 95) return "#FFD600";       // Warm - Yellow
            if (temp < 110) return "#FF9100";      // Hot - Orange
            return "#FF1744";                      // Overheat - Red
        }
        return "#757575";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

/// <summary>
/// RPM to Color (Green -> Yellow -> Red zones)
/// </summary>
public sealed class RpmToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is double rpm)
        {
            if (rpm < 1000) return "#2979FF";      // Idle - Blue
            if (rpm < 2000) return "#00E676";      // Normal - Green
            if (rpm < 2200) return "#FFD600";      // High - Yellow
            if (rpm < 2400) return "#FF9100";      // Very High - Orange
            return "#FF1744";                      // Redline - Red
        }
        return "#757575";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

/// <summary>
/// Pressure to Color (Hydraulic)
/// </summary>
public sealed class PressureToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is double pressureKpa)
        {
            var pressureMpa = pressureKpa / 1000.0;
            if (pressureMpa < 5) return "#2979FF";      // Low - Blue
            if (pressureMpa < 20) return "#00E676";     // Normal - Green
            if (pressureMpa < 30) return "#FFD600";     // High - Yellow
            if (pressureMpa < 35) return "#FF9100";     // Very High - Orange
            return "#FF1744";                           // Danger - Red
        }
        return "#757575";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}