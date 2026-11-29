using System;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace Synth
{
    // The "Now Playing" screen.
    // Animated version: spectrum bars, rainbow title, progress bar, drawn with ANSI escape codes
    // at ~30 fps without flicker (cursor goes home and the frame is overwritten, no Console.Clear).
    // Plain version: simple text, used when the console doesn't support escape codes.
    internal static class NowPlayingScreen
    {
        private enum VisualMode { Smooth, Blocks, Off }

        private const int FrameMs = 33;
        private const string Esc = "\x1b[";
        private const string SmoothBlocks = " ▁▂▃▄▅▆▇█";

        // remembered between visits to the screen
        private static VisualMode _mode = VisualMode.Smooth;

        public static void Show(Client client)
        {
            if (ConsoleEffects.TryEnable())
                RunAnimated(client);
            else
                RunPlain(client);
        }

        // shared key handling; returns false when the user wants to leave the screen
        private static bool HandleKey(Client client, ConsoleKeyInfo key)
        {
            if (key.Key == ConsoleKey.Escape)
                return false;

            switch (char.ToLowerInvariant(key.KeyChar))
            {
                case 'p': client.Pause(); break;
                case 'r': client.Resume(); break;
                case ' ':
                    if (client.Playing) client.Pause();
                    else client.Resume();
                    break;
                case 's': client.Stop(); break;
                case 'n':
                    Song? before = client.GetCurrentSong();
                    client.NextSong();
                    if (client.GetCurrentSong() == before)
                        Ui.Notify("This is the last song.", error: true);
                    break;
            }
            return true;
        }

        private static string StatusText(Client client) =>
            client.Playing ? "PLAYING" : client.IsPaused ? "PAUSED" : "STOPPED";

        // ----------------------------
        // ANIMATED SCREEN
        // ----------------------------

        private static void RunAnimated(Client client)
        {
            using AudioMeter? meter = AudioMeter.TryCreate();
            var spectrum = new Spectrum();
            var frame = new StringBuilder(16384);
            var clock = Stopwatch.StartNew();
            double lastTime = 0;
            int lastWidth = -1, lastHeight = -1;

            Console.Write($"{Esc}?25l{Esc}2J");
            try
            {
                while (true)
                {
                    Song? song = client.GetCurrentSong();
                    if (song == null) return;

                    double now = clock.Elapsed.TotalSeconds;
                    double dt = Math.Min(0.1, now - lastTime);
                    lastTime = now;

                    int width = Math.Max(1, Console.WindowWidth);
                    int height = Math.Max(1, Console.WindowHeight);
                    if (width != lastWidth || height != lastHeight)
                    {
                        Console.Write($"{Esc}2J"); // window resized: wipe leftovers
                        lastWidth = width;
                        lastHeight = height;
                    }

                    frame.Clear();
                    BuildFrame(frame, client, song, spectrum, meter, now, dt, width, height);
                    Console.Write(frame.ToString());

                    // wait for the next frame, but react to keys immediately
                    while (!Console.KeyAvailable && (clock.Elapsed.TotalSeconds - now) * 1000 < FrameMs)
                        Thread.Sleep(5);

                    while (Console.KeyAvailable)
                    {
                        ConsoleKeyInfo key = Console.ReadKey(intercept: true);
                        if (char.ToLowerInvariant(key.KeyChar) == 'v')
                            _mode = (VisualMode)(((int)_mode + 1) % 3);
                        else if (!HandleKey(client, key))
                            return;
                    }
                }
            }
            finally
            {
                // wipe so the menu we return to is drawn on a clean screen
                Console.Write($"{Esc}0m{Esc}2J{Esc}H");
            }
        }

        private static void BuildFrame(StringBuilder sb, Client client, Song song, Spectrum spectrum,
            AudioMeter? meter, double time, double dt, int width, int height)
        {
            sb.Append($"{Esc}H"); // cursor to top-left

            if (width < 30 || height < 14)
            {
                AppendLine(sb, "", "Window too small - make it bigger.");
                AppendLine(sb, "", $"{song.Title} [{StatusText(client)}]  {client.GetCurrentSongTime()}");
                sb.Append($"{Esc}0m{Esc}J");
                return;
            }

            bool unicode = _mode == VisualMode.Smooth;
            int contentWidth = Math.Min(width - 4, 76);
            string pad = new string(' ', (width - contentWidth) / 2);
            bool active = client.Playing && !client.IsPaused;

            string modeName = _mode switch { VisualMode.Smooth => "smooth", VisualMode.Blocks => "blocks", _ => "off" };
            var hintLines = Ui.LayoutHints(contentWidth, new[]
            {
                ("Space", "Play/Pause"), ("S", "Stop"), ("N", "Next"), ("V", $"Visuals:{modeName}"), ("Esc", "Back"),
            });

            // ---- header ----
            AppendLine(sb, pad, "");
            string logo = "♫ SYNTH";
            string headerText = " » Now playing ";
            sb.Append(pad).Append(Ui.Bold);
            Ui.AppendGradient(sb, logo);
            sb.Append(Ui.NoBold).Append(Fg(Ui.Faint)).Append(" » ").Append(Fg(Ui.Text)).Append(Ui.Bold).Append("Now playing ").Append(Ui.NoBold);
            int ruleLength = Math.Max(0, contentWidth - logo.Length - headerText.Length);
            for (int i = 0; i < ruleLength; i++)
                sb.Append(Fg(Ui.Gradient(i / (double)Math.Max(1, ruleLength)))).Append('─');
            EndLine(sb);
            AppendLine(sb, pad, "");

            // ---- title (rainbow wave) + artist ----
            sb.Append(pad).Append($"{Esc}1m");
            AppendRainbow(sb, Truncate(song.Title, contentWidth), time);
            sb.Append($"{Esc}0m");
            EndLine(sb);
            string artistLine = $"{string.Join(", ", song.Artists)}  ·  {song.SongGenre}";
            AppendLine(sb, pad, Fg(150, 150, 170) + Truncate(artistLine, contentWidth));
            AppendLine(sb, pad, "");

            // ---- spectrum ----
            // fills the rows left over by the other parts; hidden if the window is too short
            int spectrumHeight = Math.Min(14, height - 12 - hintLines.Count);
            if (_mode == VisualMode.Off || spectrumHeight < 2)
            {
                for (int i = 0; i < spectrumHeight + 1; i++)
                    AppendLine(sb, pad, "");
            }
            else
            {
                const int barWidth = 2, gap = 1;
                int barCount = Math.Max(1, (contentWidth + gap) / (barWidth + gap));
                string offset = new string(' ', (contentWidth - (barCount * (barWidth + gap) - gap)) / 2);

                spectrum.Update(barCount, dt, time, active, meter?.GetPeak());
                AppendSpectrum(sb, pad + offset, spectrum, spectrumHeight, barWidth, gap, unicode);
            }
            AppendLine(sb, pad, "");

            // ---- status + progress ----
            double position = client.GetCurrentSongPosition();
            double duration = Math.Max(1, song.Duration);
            double progress = Math.Clamp(position / duration, 0, 1);

            string status = StatusText(client);
            string icon = client.Playing ? "►" : client.IsPaused ? "‖" : "■";
            // playing icon gently pulses
            double pulse = client.Playing ? 0.65 + 0.35 * Math.Sin(time * 6) : 0.6;
            var statusColor = client.Playing ? (80, 230, 120) : client.IsPaused ? (240, 200, 60) : (230, 80, 80);

            string left = $"{icon} {status,-7}  {FormatTime(position, duration)} ";
            string right = $" {FormatTime(duration)}";
            int barLength = Math.Max(5, contentWidth - left.Length - right.Length);

            sb.Append(pad)
              .Append(Fg((int)(statusColor.Item1 * pulse), (int)(statusColor.Item2 * pulse), (int)(statusColor.Item3 * pulse)))
              .Append($"{Esc}1m").Append(icon).Append($"{Esc}0m")
              .Append(Fg(statusColor.Item1, statusColor.Item2, statusColor.Item3)).Append(left.Substring(icon.Length));
            AppendProgressBar(sb, progress, barLength, time, unicode);
            sb.Append(Fg(150, 150, 170)).Append(right);
            EndLine(sb);

            AppendUpNext(sb, pad, client, contentWidth);

            var notice = Ui.TakeNotice();
            AppendLine(sb, pad, notice == null ? "" :
                Fg(notice.Value.IsError ? Ui.Bad : Ui.Good) + Truncate("• " + notice.Value.Text, contentWidth));

            // ---- key hints (wrapped over several lines in narrow windows) ----
            for (int i = 0; i < hintLines.Count; i++)
            {
                sb.Append(pad).Append(hintLines[i]);
                if (i < hintLines.Count - 1) EndLine(sb);
            }
            sb.Append($"{Esc}0m{Esc}K"); // no newline on the last line, so the window never scrolls
            sb.Append($"{Esc}J{Esc}H");  // erase anything below, park cursor top-left
        }

        // "Up next  ► Title · Artist            Road trip · 3/12"
        private static void AppendUpNext(StringBuilder sb, string pad, Client client, int width)
        {
            Song? next = client.PeekNextSong();
            var (position, count) = client.GetQueuePosition();
            string queueInfo = position > 0 ? $"{client.QueueName} · {position}/{count}" : client.QueueName;
            queueInfo = Truncate(queueInfo, width / 3);

            const string label = "Up next  ";
            int textWidth = Math.Max(0, width - label.Length - 2 - queueInfo.Length - 2);
            string nextText = next == null
                ? Truncate("End of the list", textWidth)
                : Truncate($"{next.Title} · {string.Join(", ", next.Artists)}", textWidth);
            int gap = Math.Max(2, width - label.Length - 2 - nextText.Length - queueInfo.Length);

            sb.Append(pad).Append(Fg(Ui.Muted)).Append(label)
              .Append(Fg(next == null ? Ui.Faint : Ui.Accent)).Append(next == null ? "■ " : "► ")
              .Append(Fg(next == null ? Ui.Faint : Ui.Text)).Append(nextText)
              .Append(new string(' ', gap))
              .Append(Fg(Ui.Faint)).Append(queueInfo);
            EndLine(sb);
        }

        private static void AppendSpectrum(StringBuilder sb, string indent, Spectrum spectrum, int rows,
            int barWidth, int gap, bool unicode)
        {
            double[] values = spectrum.Values;
            double[] peaks = spectrum.Peaks;
            string gapText = new string(' ', gap);

            for (int row = 0; row < rows; row++)
            {
                int fromBottom = rows - 1 - row;
                // one colour per row: green at the bottom -> yellow -> red at the top
                var (r, g, b) = HsvToRgb(130 - 130.0 * fromBottom / Math.Max(1, rows - 1), 0.85, 1.0);
                sb.Append(indent).Append(Fg(r, g, b));

                for (int i = 0; i < values.Length; i++)
                {
                    int units = (int)(values[i] * rows * 8) - fromBottom * 8; // eighths of a cell
                    int peakRow = (int)(peaks[i] * rows);
                    char cell;

                    if (units > 0)
                    {
                        int fill = Math.Min(8, units);
                        cell = unicode ? SmoothBlocks[fill] : fill >= 6 ? '█' : fill >= 2 ? '▄' : ' ';
                    }
                    else if (peaks[i] > 0.03 && peakRow == fromBottom)
                    {
                        // falling "peak cap" above the bar, drawn white
                        sb.Append(Fg(235, 235, 245)).Append('▀', barWidth).Append(Fg(r, g, b));
                        if (i < values.Length - 1) sb.Append(gapText);
                        continue;
                    }
                    else
                    {
                        cell = ' ';
                    }

                    sb.Append(cell, barWidth);
                    if (i < values.Length - 1) sb.Append(gapText);
                }
                EndLine(sb);
            }

            // dim "reflection" row under the bars
            sb.Append(indent).Append(Fg(45, 70, 55));
            for (int i = 0; i < values.Length; i++)
            {
                sb.Append(values[i] > 0.12 ? '▀' : ' ', barWidth);
                if (i < values.Length - 1) sb.Append(gapText);
            }
            EndLine(sb);
        }

        private static void AppendProgressBar(StringBuilder sb, double progress, int length, double time, bool unicode)
        {
            int filled = (int)Math.Round(progress * (length - 1));
            for (int i = 0; i < length; i++)
            {
                if (i < filled)
                {
                    // cyan -> magenta gradient with a slow shimmer moving along the bar
                    double hue = 190 + 110.0 * i / Math.Max(1, length - 1) + 15 * Math.Sin(time * 3 - i * 0.3);
                    var (r, g, b) = HsvToRgb(hue, 0.75, 1.0);
                    sb.Append(Fg(r, g, b)).Append(unicode ? '━' : '█');
                }
                else if (i == filled)
                {
                    sb.Append(Fg(255, 255, 255)).Append(unicode ? '●' : '█');
                }
                else
                {
                    sb.Append(Fg(70, 70, 90)).Append(unicode ? '─' : '░');
                }
            }
        }

        private static void AppendRainbow(StringBuilder sb, string text, double time)
        {
            for (int i = 0; i < text.Length; i++)
            {
                var (r, g, b) = HsvToRgb((i * 12 - time * 90) % 360, 0.6, 1.0);
                sb.Append(Fg(r, g, b)).Append(text[i]);
            }
        }


        private static void AppendLine(StringBuilder sb, string pad, string content)
        {
            sb.Append(pad).Append(content);
            EndLine(sb);
        }

        // reset colour, erase the rest of the line, go to next line
        private static void EndLine(StringBuilder sb) => sb.Append($"{Esc}0m{Esc}K\r\n");

        private static string Fg(int r, int g, int b) => Ui.Fg((r, g, b));
        private static string Fg((int R, int G, int B) c) => Ui.Fg(c);

        private static (int, int, int) HsvToRgb(double hue, double saturation, double value) =>
            Ui.Hsv(hue, saturation, value);

        private static string Truncate(string text, int max) => Ui.Truncate(text, max);

        private static string FormatTime(double seconds) => Ui.FormatTime(seconds);
        private static string FormatTime(double seconds, double reference) => Ui.FormatTime(seconds, reference);

        // ----------------------------
        // PLAIN FALLBACK SCREEN
        // ----------------------------

        private static void RunPlain(Client client)
        {
            while (true)
            {
                Song? song = client.GetCurrentSong();
                if (song == null) return;

                double duration = Math.Max(1, song.Duration);
                double progress = Math.Clamp(client.GetCurrentSongPosition() / duration, 0, 1);
                int filled = (int)(progress * 30);

                Console.Clear();
                Console.WriteLine("-- Now Playing ------------------------------");
                Console.WriteLine($"  Title  : {song.Title}");
                Console.WriteLine($"  Artist : {string.Join(", ", song.Artists)}");
                Console.WriteLine($"  Genre  : {song.SongGenre}");
                Console.WriteLine($"  Status : [{StatusText(client)}]");
                Console.WriteLine($"  Time   : {client.GetCurrentSongTime()}");
                Song? next = client.PeekNextSong();
                Console.WriteLine($"  Next   : {(next == null ? "(end of the list)" : $"{next.Title} - {string.Join(", ", next.Artists)}")}");
                Console.WriteLine($"  Queue  : {client.QueueName} ({client.GetQueuePosition().Position}/{client.GetQueuePosition().Count})");
                Console.WriteLine($"  [{new string('#', filled)}{new string('-', 30 - filled)}]");
                Console.WriteLine("---------------------------------------------");
                Console.WriteLine("\n[P] Pause  [R] Resume  [Space] Toggle  [S] Stop  [N] Next  [Esc] Back");

                // refresh once per second
                int waited = 0;
                while (!Console.KeyAvailable && waited < 20)
                {
                    Thread.Sleep(50);
                    waited++;
                }
                if (!Console.KeyAvailable) continue;

                if (!HandleKey(client, Console.ReadKey(intercept: true)))
                    return;
            }
        }

        // ----------------------------
        // SPECTRUM ANIMATION STATE
        // ----------------------------

        // Holds bar heights (0..1) and animates them each frame.
        // With a real AudioMeter the overall height follows the music's loudness;
        // without one a fake ~120 BPM beat is simulated so it still looks alive.
        private sealed class Spectrum
        {
            private readonly Random _random = new();
            private double[] _peakHold = Array.Empty<double>();
            private double _level;

            public double[] Values { get; private set; } = Array.Empty<double>();
            public double[] Peaks { get; private set; } = Array.Empty<double>();

            public void Update(int barCount, double dt, double time, bool active, float? meterPeak)
            {
                if (Values.Length != barCount)
                {
                    Values = new double[barCount];
                    Peaks = new double[barCount];
                    _peakHold = new double[barCount];
                }

                double energy;
                if (!active)
                {
                    energy = 0;
                }
                else if (meterPeak is float peak)
                {
                    // fast attack, slower release so it doesn't look jittery
                    double target = Math.Pow(peak, 0.6);
                    _level = target > _level ? target : Math.Max(target, _level - dt * 1.2);
                    energy = _level;
                }
                else
                {
                    double beat = Math.Pow(0.5 + 0.5 * Math.Cos(time * Math.PI * 4), 6); // 120 BPM
                    energy = 0.45 + 0.4 * beat + 0.1 * Math.Sin(time * 0.7);
                }

                for (int i = 0; i < barCount; i++)
                {
                    double x = barCount == 1 ? 0 : i / (double)(barCount - 1);

                    // bass bars are taller, plus a slowly moving "hump" across the spectrum
                    double shape = (1.0 - 0.45 * x) * (0.85 + 0.15 * Math.Sin(x * Math.PI * 3 + time * 0.8));
                    double wobble = (0.5 + 0.5 * Math.Sin(time * (3.1 + i * 0.37) + i * 1.7))
                                  * (0.5 + 0.5 * Math.Sin(time * (1.3 + i * 0.11) + i));
                    double target = Math.Clamp(energy * shape * (0.4 + 0.45 * wobble + 0.15 * _random.NextDouble()), 0, 1);

                    // rise quickly, fall with "gravity"
                    if (target > Values[i])
                        Values[i] += (target - Values[i]) * Math.Min(1, dt * 25);
                    else
                        Values[i] = Math.Max(target, Values[i] - dt * 1.6);

                    // peak caps hold for a moment, then fall slowly
                    if (Values[i] >= Peaks[i])
                    {
                        Peaks[i] = Values[i];
                        _peakHold[i] = 0.35;
                    }
                    else if (_peakHold[i] > 0)
                    {
                        _peakHold[i] -= dt;
                    }
                    else
                    {
                        Peaks[i] = Math.Max(Values[i], Peaks[i] - dt * 0.5);
                    }
                }
            }
        }
    }
}
