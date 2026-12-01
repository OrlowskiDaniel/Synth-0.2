using System;
using System.Runtime.InteropServices;

namespace Synth
{
    // Reads the current output volume peak (0..1) of the default speakers
    // via the Windows Core Audio API (IAudioMeterInformation).
    // This lets the visualizer react to the real loudness of the music.
    // If it can't be created, TryCreate returns null and the visualizer simulates the bars.
    // Note: it measures ALL sound on the default device, not only Synth.
    internal sealed class AudioMeter : IDisposable
    {
        private const int eRender = 0;
        private const int eMultimedia = 1;
        private const int CLSCTX_ALL = 0x17;

        private IAudioMeterInformation? _meter;
        private object? _device;
        private object? _enumerator;

        private AudioMeter(object enumerator, object device, IAudioMeterInformation meter)
        {
            _enumerator = enumerator;
            _device = device;
            _meter = meter;
        }

        public static AudioMeter? TryCreate()
        {
            if (!OperatingSystem.IsWindows()) return null;
            try
            {
                var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out IMMDevice device);

                Guid iid = typeof(IAudioMeterInformation).GUID;
                device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out object meterObject);
                return new AudioMeter(enumerator, device, (IAudioMeterInformation)meterObject);
            }
            catch (Exception)
            {
                return null;
            }
        }

        // current peak level 0..1, or null if the meter stopped working (e.g. device unplugged)
        public float? GetPeak()
        {
            if (_meter == null) return null;
            try
            {
                _meter.GetPeakValue(out float peak);
                return Math.Clamp(peak, 0f, 1f);
            }
            catch (Exception)
            {
                Dispose();
                return null;
            }
        }

        public void Dispose()
        {
            if (!OperatingSystem.IsWindows()) return;
            Release(ref _meter);
            Release(ref _device);
            Release(ref _enumerator);
        }

        private static void Release<T>(ref T? comObject) where T : class
        {
            if (comObject != null && Marshal.IsComObject(comObject))
            {
                try { Marshal.ReleaseComObject(comObject); } catch (Exception) { }
            }
            comObject = null;
        }

        // ---- COM interop definitions (Windows Core Audio) ----

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorComObject { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
            void GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            void Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
                [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioMeterInformation
        {
            void GetPeakValue(out float peak);
        }
    }
}
