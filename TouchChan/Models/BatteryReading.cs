namespace TouchChan.Models;

internal enum BatteryMode { Unavailable, Absent, Discharging, Charging, PluggedIn }

internal readonly record struct BatteryReading(
    BatteryMode Mode, int? Percent = null, double? RemainingWh = null, double? Watts = null,
    TimeSpan? TimeLeft = null, double? FullWh = null);

/// <summary>Average the last 30 one-second samples. Do not mix charge and discharge measurements.</summary>
internal sealed class BatteryAverage
{
    private readonly Queue<double> _rates = new();
    private BatteryMode _mode;

    public BatteryReading Add(BatteryReading reading)
    {
        if (_mode != reading.Mode || reading.Watts == null) _rates.Clear();
        _mode = reading.Mode;
        if (reading.Watts is not > 0) return reading;
        if (_rates.Count == 30) _rates.Dequeue();
        _rates.Enqueue(reading.Watts.Value);
        var average = _rates.Average();

        var time = reading.TimeLeft;
        if (time == null && reading.RemainingWh is { } remaining)
        {
            double? energy = _mode == BatteryMode.Charging ? reading.FullWh - remaining : remaining;
            if (energy is > 0 && energy / average < 1000)
                time = TimeSpan.FromHours(energy.Value / average);
        }
        return reading with { Watts = average, TimeLeft = time };
    }
}
