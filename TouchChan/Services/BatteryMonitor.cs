using System.Runtime.InteropServices;
using R3;
using TouchChan.Models;
using Windows.Win32;
using Windows.Win32.System.Power;

namespace TouchChan.Services;

/// <summary>Read the aggregate battery, including machines with more than one pack.</summary>
internal static class BatteryMonitor
{
    public static Observable<BatteryReading> Observe()
    {
        var average = new BatteryAverage();
        return Observable.Timer(TimeSpan.Zero, TimeSpan.FromSeconds(1))
            .Select(_ => average.Add(Read()))
            .DistinctUntilChanged();
    }

    internal static BatteryReading Read()
    {
        bool hasStatus = PInvoke.GetSystemPowerStatus(out var status);
        SYSTEM_BATTERY_STATE state = default;
        var buffer = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref state, 1));
        bool hasState = PInvoke.CallNtPowerInformation(POWER_INFORMATION_LEVEL.SystemBatteryState, [], buffer).Value == 0;
        if (!hasState && !hasStatus) return new(BatteryMode.Unavailable);
        if (hasState ? !state.BatteryPresent : status.BatteryFlag != 255 && (status.BatteryFlag & 128) != 0)
            return new(BatteryMode.Absent);

        bool charging = hasState ? (bool)state.Charging : status.BatteryFlag != 255 && (status.BatteryFlag & 8) != 0;
        bool online = hasState ? state.AcOnLine && !state.Discharging : status.ACLineStatus == 1;
        var mode = charging ? BatteryMode.Charging : online ? BatteryMode.PluggedIn : BatteryMode.Discharging;

        double? full = state.MaxCapacity is > 0 and < uint.MaxValue ? state.MaxCapacity / 1000d : null;
        double? remaining = full.HasValue && state.RemainingCapacity <= state.MaxCapacity ? state.RemainingCapacity / 1000d : null;
        int? percent = hasStatus && status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : null;
        if (percent == null && remaining != null && full != null)
            percent = (int)Math.Round(100 * remaining.Value / full.Value);

        // The Windows rate is signed mW. A missing driver reading must not appear as zero consumption.
        var rate = unchecked((int)state.Rate);
        double? watts = rate is not (0 or int.MinValue) && mode != BatteryMode.PluggedIn
            ? Math.Abs(rate) / 1000d : null;
        uint seconds = state.EstimatedTime is > 0 and < uint.MaxValue ? state.EstimatedTime : status.BatteryLifeTime;
        TimeSpan? time = mode == BatteryMode.Discharging && seconds is > 0 and < uint.MaxValue
            ? TimeSpan.FromSeconds(seconds) : null;
        return new(mode, percent, remaining, watts, time, full);
    }
}
