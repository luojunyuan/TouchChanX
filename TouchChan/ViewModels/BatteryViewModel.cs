using TouchChan.Models;

namespace TouchChan.ViewModels;

internal sealed class BatteryViewModel(BatteryReading reading)
{
    private const string Missing = "—";
    private bool Charging => reading.Mode == BatteryMode.Charging;

    public bool HasBattery => reading.Mode is not (BatteryMode.Absent or BatteryMode.Unavailable);
    public string Status => reading.Mode switch
    {
        BatteryMode.Charging => Strings.BatteryCharging,
        BatteryMode.PluggedIn => Strings.BatteryPlugged,
        BatteryMode.Discharging => Strings.BatteryOnBattery,
        BatteryMode.Absent => Strings.NoBattery,
        _ => Strings.BatteryUnknown
    };

    public string Glyph => reading.Percent is { } percent
        ? ((char)((Charging ? 0xF5FD : 0xF5F2) + Math.Clamp((percent + 5) / 10, 0, 10))).ToString()
        : "\uF608";

    public string Percent => reading.Percent is { } percent ? $"{percent}%" : Missing;
    public double Fraction => (reading.Percent ?? 0) / 100d;
    public string PowerLabel => Charging ? Strings.BatteryChargeRate : Strings.BatteryPowerDraw;
    public string Power => reading.Watts is { } watts ? $"{watts:0.0} W" : Missing;
    public string Capacity => reading.RemainingWh is { } wh ? $"{wh:0.0} Wh" : Missing;
    public string TimeLabel => Charging ? Strings.BatteryTimeToFull : Strings.BatteryTimeLeft;
    public string TimeLeft => reading.TimeLeft switch
    {
        null => Missing,
        { TotalHours: >= 1 } t => string.Format(Strings.BatteryTimeHours, (int)t.TotalHours, t.Minutes),
        { } t => string.Format(Strings.BatteryTimeMinutes, (int)t.TotalMinutes)
    };
}
