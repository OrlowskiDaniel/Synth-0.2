using System;

namespace Synth
{
    // One place for formatting durations, so every screen shows times the same way.
    //   3 min 5 s        -> "03:05"
    //   1 h 15 min 30 s  -> "1:15:30"
    //   100 h            -> "100:00:00"
    // (TimeSpan's "mm:ss" format only shows the minutes inside the current hour,
    //  so a 75 minute audiobook used to show up as "15:00".)
    internal static class TimeFormat
    {
        public static string Format(double seconds) => Format(seconds, seconds);

        // formats "seconds" using the style of "reference" (usually the song length),
        // so position and length line up: "0:05:12 / 1:02:33" instead of "05:12 / 1:02:33"
        public static string Format(double seconds, double reference)
        {
            TimeSpan time = TimeSpan.FromSeconds(Math.Max(0, Math.Floor(seconds)));
            bool withHours = Math.Max(seconds, reference) >= 3600;

            return withHours
                ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
                : $"{time.Minutes:00}:{time.Seconds:00}";
        }
    }
}
