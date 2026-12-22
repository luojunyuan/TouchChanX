using System.Runtime.InteropServices;
using System.Diagnostics;
using Windows.Win32;
using Windows.Win32.Devices.HumanInterfaceDevice;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TouchChan.Input;

public sealed class TouchDigitizer : IDisposable
{
    private const uint PBT_APMRESUMEAUTOMATIC = 0x0012;
    private const uint PBT_APMRESUMECRITICAL = 0x0006;
    private const uint PBT_APMRESUMESUSPEND = 0x0007;
    private const int HIDP_STATUS_SUCCESS = 0x00110000;
    private const ushort GenericDesktopPage = 0x01;
    private const ushort DigitizerUsagePage = 0x0D;
    private const ushort ContactIdentifierId = 0x51;
    private const ushort ContactCountId = 0x54;
    private const ushort TipId = 0x42;
    private const ushort XCoordinateId = 0x30;
    private const ushort YCoordinateId = 0x31;
    private const ushort TouchScreenUsage = 0x04;
    private readonly Dictionary<nint, ushort> _validDevices = [];
    private readonly List<RawPoint> _contacts = [];
    private nint _device;
    private PreparsedDataHandle? _data;
    private ushort[] _fingers = [];
    private PointerPoint _physicalMax;
    private readonly nint _hwnd;
    private int _requiringContactCount;
    private bool _sourceActive, _disposed;
    private TouchScreenCoordinateMapper _coordinateMapper;
    private readonly ContactTracker _tracker;
    private readonly Func<bool> _active;
    public bool Tracking => _sourceActive;

    public TouchDigitizer(nint hwnd, Func<bool> active, Func<System.Drawing.Point, bool> hitTest,
        Action<TouchAction, System.Drawing.Point> report)
    {
        _hwnd = hwnd;
        _active = active;
        _tracker = new(hitTest, report);
        RegisterRawTouchInput();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnregisterRawTouchInput();
        ForgetDevice();
    }

    private void RegisterRawTouchInput()
    {
        var device = new RAWINPUTDEVICE
        {
            usUsagePage = DigitizerUsagePage,
            usUsage = TouchScreenUsage,
            dwFlags = RAWINPUTDEVICE_FLAGS.RIDEV_INPUTSINK | RAWINPUTDEVICE_FLAGS.RIDEV_DEVNOTIFY,
            hwndTarget = new HWND(_hwnd),
        };

        if (!PInvoke.RegisterRawInputDevices([device], (uint)Marshal.SizeOf<RAWINPUTDEVICE>()))
            throw new InvalidOperationException("Failed to register the gesture raw input device.");
    }

    private void UnregisterRawTouchInput()
    {
        var device = new RAWINPUTDEVICE
        {
            usUsagePage = DigitizerUsagePage,
            usUsage = TouchScreenUsage,
            dwFlags = RAWINPUTDEVICE_FLAGS.RIDEV_REMOVE,
        };

        _ = PInvoke.RegisterRawInputDevices([device], (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    public void Receive(uint message, nuint wParam, nint lParam)
    {
        try
        {
            if (!_disposed)
            {
                switch (message)
                {
                    case PInvoke.WM_INPUT:
                        if (_active()) ProcessInputCommand(lParam);
                        else if (_sourceActive) ResetCapture();
                        break;
                    case PInvoke.WM_INPUT_DEVICE_CHANGE:
                        // RIDEV_DEVNOTIFY reports devices already present on registration.
                        // Re-registering here would enqueue another arrival indefinitely.
                        ForgetDevice();
                        _validDevices.Clear();
                        break;
                    case PInvoke.WM_DISPLAYCHANGE:
                    case PInvoke.WM_SETTINGCHANGE:
                        ForgetDevice();
                        break;
                    case PInvoke.WM_POWERBROADCAST when IsResumeNotification(wParam):
                        ForgetDevice();
                        _validDevices.Clear();
                        RefreshRawTouchInput();
                        break;
                    case PInvoke.WM_POWERBROADCAST:
                    case PInvoke.WM_ENDSESSION:
                        ResetCapture();
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Debug.WriteLine($"Gesture recognition failed: {ex}");
            ForgetDevice();
        }
    }

    private void RefreshRawTouchInput()
    {
        if (_disposed)
            return;

        try
        {
            RegisterRawTouchInput();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ExternalException)
        {
            Debug.WriteLine($"Failed to refresh raw touch input: {ex}");
        }
    }

    private static bool IsResumeNotification(nuint wParam) =>
        wParam is PBT_APMRESUMEAUTOMATIC or PBT_APMRESUMECRITICAL or PBT_APMRESUMESUSPEND;

    private unsafe void ProcessInputCommand(nint rawInputHandle)
    {
        uint size = 0;
        uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        _ = PInvoke.GetRawInputData(
            new HRAWINPUT((void*)rawInputHandle),
            RAW_INPUT_DATA_COMMAND_FLAGS.RID_INPUT,
            null,
            &size,
            headerSize);

        if (size < headerSize + 8 || size > 1024 * 1024)
            return;

        nint buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            uint readSize = PInvoke.GetRawInputData(
                new HRAWINPUT((void*)rawInputHandle),
                RAW_INPUT_DATA_COMMAND_FLAGS.RID_INPUT,
                (void*)buffer,
                &size,
                headerSize);
            if (readSize != size)
                return;

            var header = Marshal.PtrToStructure<RAWINPUTHEADER>(buffer);
            if (header.dwType != (uint)RID_DEVICE_INFO_TYPE.RIM_TYPEHID || header.dwSize != readSize)
                return;

            var handle = (nint)header.hDevice;
            if (!_validDevices.TryGetValue(handle, out var usage))
            {
                if (!ValidateDevice(handle, out usage)) return;
                _validDevices[handle] = usage;
            }
            if (usage != TouchScreenUsage || handle == 0) return;

            // RAWHID is variable-sized. Read only the header and the reports it actually contains.
            var hid = buffer + (int)headerSize;
            int packetSize = Marshal.ReadInt32(hid), packets = Marshal.ReadInt32(hid, 4);
            if (packetSize <= 0 || packets <= 0 || (long)packetSize * packets > readSize - headerSize - 8) return;
            if (_device != handle) SelectDevice(handle);
            if (_data == null || _fingers.Length == 0) return;

            for (int i = 0; i < packets; i++)
            {
                var packet = hid + 8 + i * packetSize;
                int count = GetContactCount(_data.Handle, packet, packetSize);
                if (count is < 0 or > 128) { ResetCapture(); return; }

                // Hybrid digitizers send the total on the first report and zero on continuation reports.
                if (count != 0)
                {
                    _requiringContactCount = count;
                    _contacts.Clear();
                    _sourceActive = true;
                }
                if (_requiringContactCount == 0) continue;
                foreach (var index in _fingers)
                {
                    _contacts.Add(ReadRawPoint(_data.Handle, packet, packetSize, index, _physicalMax, _coordinateMapper));
                    if (--_requiringContactCount == 0) break;
                }
                if (_requiringContactCount != 0) continue;

                _tracker.Update(_contacts);
                _sourceActive = _tracker.Tracking;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private void SelectDevice(nint handle)
    {
        ForgetDevice();
        _data = GetPreparsedData(handle);
        var nodes = GetLinkCollectionNodes(_data.Handle);
        _fingers = [..nodes.Index()
            .Where(pair => pair.Item.LinkUsagePage == DigitizerUsagePage && pair.Item.LinkUsage == 0x22)
            .Select(pair => checked((ushort)pair.Index))];
        _physicalMax = GetPhysicalMax(_data.Handle, nodes.Length);
        _coordinateMapper = TouchScreenCoordinateMapper.Create(handle);
        _device = handle;
    }

    private void ForgetDevice()
    {
        ResetCapture();
        _data?.Dispose();
        _device = 0;
        _data = null;
        _fingers = [];
    }

    private static unsafe bool ValidateDevice(nint deviceHandle, out ushort usage)
    {
        usage = 0;
        uint size = 0;
        _ = PInvoke.GetRawInputDeviceInfo(
            new HANDLE((void*)deviceHandle),
            RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_DEVICEINFO,
            null,
            &size);
        if (size < Marshal.SizeOf<RID_DEVICE_INFO>() || size > 1024 * 1024)
            return false;

        nint buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            Marshal.WriteInt32(buffer, Marshal.SizeOf<RID_DEVICE_INFO>());
            uint result = PInvoke.GetRawInputDeviceInfo(
                new HANDLE((void*)deviceHandle),
                RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_DEVICEINFO,
                (void*)buffer,
                &size);
            if (result == uint.MaxValue)
                return false;

            var info = Marshal.PtrToStructure<RID_DEVICE_INFO>(buffer);
            ushort deviceUsage = info.Anonymous.hid.usUsage;
            if (deviceUsage != TouchScreenUsage || info.Anonymous.hid.usUsagePage != DigitizerUsagePage)
                return true;

            uint nameSize = 0;
            _ = PInvoke.GetRawInputDeviceInfo(
                new HANDLE((void*)deviceHandle),
                RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_DEVICENAME,
                null,
                &nameSize);
            if (nameSize is 0 or > 32768)
                return false;

            nint nameBuffer = Marshal.AllocHGlobal(checked((int)nameSize * sizeof(char)));
            try
            {
                uint nameResult = PInvoke.GetRawInputDeviceInfo(
                    new HANDLE((void*)deviceHandle),
                    RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_DEVICENAME,
                    (void*)nameBuffer,
                    &nameSize);
                if (nameResult == uint.MaxValue)
                    return false;

                string? deviceName = Marshal.PtrToStringUni(nameBuffer);
                if (string.IsNullOrEmpty(deviceName) ||
                    deviceName.Contains("VIRTUAL_DIGITIZER", StringComparison.OrdinalIgnoreCase) ||
                    deviceName.Contains("ROOT", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                usage = deviceUsage;
                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(nameBuffer);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static unsafe int GetContactCount(PHIDP_PREPARSED_DATA preparsedData, nint rawData, int packetSize)
    {
        uint contactCount = 0;
        var status = PInvoke.HidP_GetUsageValue(
            HIDP_REPORT_TYPE.HidP_Input,
            DigitizerUsagePage,
            0,
            ContactCountId,
            out contactCount,
            preparsedData,
            new PSTR((byte*)rawData),
            (uint)packetSize);

        return IsHidSuccess(status) ? (int)contactCount : 0;
    }

    private static unsafe PreparsedDataHandle GetPreparsedData(nint deviceHandle)
    {
        uint size = 0;
        _ = PInvoke.GetRawInputDeviceInfo(
            new HANDLE((void*)deviceHandle),
            RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_PREPARSEDDATA,
            null,
            &size);
        if (size == 0 || size > 1024 * 1024)
            throw new InvalidOperationException("Raw input preparsed data is empty.");

        nint handle = Marshal.AllocHGlobal((int)size);
        uint result = PInvoke.GetRawInputDeviceInfo(
            new HANDLE((void*)deviceHandle),
            RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_PREPARSEDDATA,
            (void*)handle,
            &size);
        if (result == uint.MaxValue)
        {
            Marshal.FreeHGlobal(handle);
            throw new InvalidOperationException("GetRawInputDeviceInfo(RIDI_PREPARSEDDATA) failed.");
        }

        return new(new PHIDP_PREPARSED_DATA(handle));
    }

    private static HIDP_LINK_COLLECTION_NODE[] GetLinkCollectionNodes(PHIDP_PREPARSED_DATA preparsedData)
    {
        if (!IsHidSuccess(PInvoke.HidP_GetCaps(preparsedData, out var capabilities))) return [];
        uint count = capabilities.NumberLinkCollectionNodes;
        if (count == 0) return [];

        var nodes = new HIDP_LINK_COLLECTION_NODE[count];
        var status = PInvoke.HidP_GetLinkCollectionNodes(nodes, ref count, preparsedData);
        return IsHidSuccess(status) ? nodes : [];
    }

    private static PointerPoint GetPhysicalMax(PHIDP_PREPARSED_DATA preparsedData, int collectionCount)
    {
        int count = Math.Max(collectionCount, 1);
        var caps = new HIDP_VALUE_CAPS[count];
        ushort capsLength = (ushort)caps.Length;
        _ = PInvoke.HidP_GetSpecificValueCaps(
            HIDP_REPORT_TYPE.HidP_Input,
            GenericDesktopPage,
            0,
            XCoordinateId,
            caps,
            ref capsLength,
            preparsedData);
        int x = capsLength > 0 ? GetMaxCoordinateValue(caps) : 0;

        capsLength = (ushort)caps.Length;
        _ = PInvoke.HidP_GetSpecificValueCaps(
            HIDP_REPORT_TYPE.HidP_Input,
            GenericDesktopPage,
            0,
            YCoordinateId,
            caps,
            ref capsLength,
            preparsedData);
        int y = capsLength > 0 ? GetMaxCoordinateValue(caps) : 0;
        return new(x, y);
    }

    private static int GetMaxCoordinateValue(HIDP_VALUE_CAPS[] caps)
    {
        foreach (var cap in caps)
        {
            int value = cap.PhysicalMax != 0 ? cap.PhysicalMax : cap.LogicalMax;
            if (value != 0)
                return value;
        }

        return 0;
    }

    private static unsafe RawPoint ReadRawPoint(
        PHIDP_PREPARSED_DATA preparsedData,
        nint packet,
        int packetSize,
        ushort nodeIndex,
        PointerPoint physicalMax,
        TouchScreenCoordinateMapper coordinateMapper)
    {
        var idStatus = PInvoke.HidP_GetUsageValue(
            HIDP_REPORT_TYPE.HidP_Input,
            DigitizerUsagePage,
            nodeIndex,
            ContactIdentifierId,
            out var contactId,
            preparsedData,
            new PSTR((byte*)packet),
            (uint)packetSize);

        var xStatus = PInvoke.HidP_GetScaledUsageValue(
            HIDP_REPORT_TYPE.HidP_Input,
            GenericDesktopPage,
            nodeIndex,
            XCoordinateId,
            out var physicalX,
            preparsedData,
            new PSTR((byte*)packet),
            (uint)packetSize);
        var yStatus = PInvoke.HidP_GetScaledUsageValue(
            HIDP_REPORT_TYPE.HidP_Input,
            GenericDesktopPage,
            nodeIndex,
            YCoordinateId,
            out var physicalY,
            preparsedData,
            new PSTR((byte*)packet),
            (uint)packetSize);

        if (!IsHidSuccess(idStatus) || !IsHidSuccess(xStatus) || !IsHidSuccess(yStatus) || physicalMax.X <= 0 || physicalMax.Y <= 0)
            throw new InvalidDataException("Incomplete touch report.");

        bool isTip = IsTipContact(preparsedData, packet, packetSize, nodeIndex);
        return new((int)contactId, isTip, coordinateMapper.Map(physicalX, physicalY, physicalMax.X, physicalMax.Y));
    }

    private static unsafe bool IsTipContact(PHIDP_PREPARSED_DATA preparsedData, nint packet, int packetSize, ushort nodeIndex)
    {
        Span<ushort> usages = stackalloc ushort[32];
        uint usageLength = (uint)usages.Length;
        var status = PInvoke.HidP_GetUsages(
            HIDP_REPORT_TYPE.HidP_Input,
            DigitizerUsagePage,
            nodeIndex,
            usages,
            ref usageLength,
            preparsedData,
            new PSTR((byte*)packet),
            (uint)packetSize);
        if (!IsHidSuccess(status)) throw new InvalidDataException("Missing touch usage information.");
        return usages[..(int)usageLength].Contains(TipId);
    }

    private void ResetCapture()
    {
        _tracker.Reset();
        _contacts.Clear();
        _requiringContactCount = 0;
        _sourceActive = false;
    }

    private static bool IsHidSuccess(NTSTATUS status) =>
        (int)status.Value == HIDP_STATUS_SUCCESS;

    private readonly record struct PointerPoint(int X, int Y);

    private sealed class PreparsedDataHandle(PHIDP_PREPARSED_DATA handle) : IDisposable
    {
        public PHIDP_PREPARSED_DATA Handle { get; } = handle;

        public void Dispose() => Marshal.FreeHGlobal(Handle.Value);
    }
}
