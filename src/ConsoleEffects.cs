using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Synth
{
    // Turns on ANSI / VT escape-code support in the Windows console (cmd, Windows Terminal).
    // Windows 10+ supports it but cmd has it OFF by default, so we enable it via SetConsoleMode.
    // If anything fails (old Windows, output redirected to a file, SYNTH_NO_FX=1 set)
    // effects are reported as unavailable and the app uses plain text instead.
    internal static class ConsoleEffects
    {
        private const int STD_OUTPUT_HANDLE = -11;
        private const uint ENABLE_PROCESSED_OUTPUT = 0x0001;
        private const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004;

        private static bool? _enabled;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int nStdHandle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

        // true if escape codes work; only tries once and remembers the answer
        public static bool TryEnable()
        {
            _enabled ??= Enable();
            return _enabled.Value;
        }

        private static bool Enable()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SYNTH_NO_FX")))
                return false;
            if (!OperatingSystem.IsWindows() || Console.IsOutputRedirected || Console.IsInputRedirected)
                return false;

            try
            {
                IntPtr handle = GetStdHandle(STD_OUTPUT_HANDLE);
                if (handle == IntPtr.Zero || handle == new IntPtr(-1))
                    return false;
                if (!GetConsoleMode(handle, out uint mode))
                    return false;

                uint wanted = mode | ENABLE_PROCESSED_OUTPUT | ENABLE_VIRTUAL_TERMINAL_PROCESSING;
                if (wanted != mode && !SetConsoleMode(handle, wanted))
                    return false;

                // block / note characters need UTF-8 output
                Console.OutputEncoding = Encoding.UTF8;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
