using System.Runtime.InteropServices;
using TouchChan.Models;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;
using Windows.Win32.Media.Audio.Endpoints;
using Windows.Win32.System.Com;

namespace TouchChan.Services;

/// <summary>Resolve the current playback endpoint per step. All COM objects stay on the worker thread.</summary>
internal static class EndpointVolume
{
    internal static unsafe double? Step(MenuAction action)
    {
        IMMDeviceEnumerator? devices = null;
        IMMDevice? device = null;
        object? endpoint = null;
        try
        {
            devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            devices.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out device);
            Guid id = typeof(IAudioEndpointVolume).GUID;
            device.Activate(&id, CLSCTX.CLSCTX_ALL, null, out endpoint);
            var volume = (IAudioEndpointVolume)endpoint;
            BOOL muted;
            volume.GetMute(&muted);
            volume.GetMasterVolumeLevelScalar(out float current);
            float next = Math.Clamp(current + (action == MenuAction.VolumeUp ? .06f : -.06f), 0, 1);
            volume.SetMasterVolumeLevelScalar(next, null);
            if (muted) volume.SetMute(false, null);
            return next;
        }
        catch (Exception e) when (e is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            if (endpoint != null) Marshal.ReleaseComObject(endpoint);
            if (device != null) Marshal.ReleaseComObject(device);
            if (devices != null) Marshal.ReleaseComObject(devices);
        }
    }
}
