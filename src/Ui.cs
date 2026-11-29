using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace Synth
{
    // Shared look & feel for every screen.
    // "Fancy" mode uses ANSI escape codes (24-bit colour, cursor movement) which cmd on Windows 10/11 supports
    // once ConsoleEffects enables them. When they are not available every screen uses its plain text version.
    //
    // Only characters from the classic console code page (box lines, blocks, arrows, ♪ ♫ ► •) are used here,
    // so they render in every Windows console font (Consolas, Cascadia, Lucida Console).
    internal static class Ui
    {
        public const string Esc = "\x1b[";
        public const string Reset = "\x1b[0m";
        public const string Bold = "\x1b[1m";
        public const string NoBold = "\x1b[22m";
        public const string Underline = "\x1b[4m";
        public const string NoUnderline = "\x1b[24m";

        // ---- colour palette ----
        public static readonly (int R, int G, int B) Text = (230, 230, 240);
        public static readonly (int R, int G, int B) Muted = (150, 150, 170);
        public static readonly (int R, int G, int B) Faint = (80, 80, 100);
        public static readonly (int R, int G, int B) Accent = (80, 220, 255);
        public static readonly (int R, int G, int B) Accent2 = (200, 110, 255);
        public static readonly (int R, int G, int B) Good = (80, 230, 120);
        public static readonly (int R, int G, int B) Warn = (240, 200, 60);
        public static readonly (int R, int G, int B) Bad = (240, 90, 90);
        public static readonly (int R, int G, int B) Selection = (28, 62, 98);
        public static readonly (int R, int G, int B) DialogBg = (24, 28, 44);
        public static readonly (int R, int G, int B) FieldBg = (45, 52, 78);
        public static readonly (int R, int G, int B) KeyText = (15, 20, 30);

        // true when escape codes work in this console
        public static bool Fancy => ConsoleEffects.TryEnable();

        // the client is used to show the mini player at the bottom of menus
        public static Client? Player { get; set; }

        public static int Width
        {
            get { try { return Math.Max(1, Console.WindowWidth); } catch (IOException) { return 80; } }
        }

        public static int Height
        {
            get { try { return Math.Max(1, Console.WindowHeight); } catch (IOException) { return 25; } }
        }

        // ---- colour helpers ----

        public static string Fg((int R, int G, int B) c) => $"{Esc}38;2;{c.R};{c.G};{c.B}m";
        public static string Bg((int R, int G, int B) c) => $"{Esc}48;2;{c.R};{c.G};{c.B}m";

        public static (int R, int G, int B) Mix((int R, int G, int B) a, (int R, int G, int B) b, double t)
        {
            t = Math.Clamp(t, 0, 1);
            return ((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // cyan -> purple brand gradient, t in 0..1
        public static (int R, int G, int B) Gradient(double t) => Mix(Accent, Accent2, t);

        public static (int R, int G, int B) Hsv(double hue, double saturation, double value)
        {
            hue = ((hue % 360) + 360) % 360;
            double c = value * saturation;
            double x = c * (1 - Math.Abs(hue / 60 % 2 - 1));
            double m = value - c;
            (double r, double g, double b) = hue switch
            {
                < 60 => (c, x, 0.0),
                < 120 => (x, c, 0.0),
                < 180 => (0.0, c, x),
                < 240 => (0.0, x, c),
                < 300 => (x, 0.0, c),
                _ => (c, 0.0, x)
            };
            return ((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
        }

        // writes text where every character gets the next colour of the brand gradient
        public static void AppendGradient(StringBuilder sb, string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != ' ')
                    sb.Append(Fg(Gradient(text.Length == 1 ? 0 : i / (double)(text.Length - 1))));
                sb.Append(text[i]);
            }
        }

        // ---- text helpers ----

        public static string Truncate(string text, int max)
        {
            if (max <= 0) return "";
            if (text.Length <= max) return text;
            return max <= 3 ? text[..max] : text[..(max - 3)] + "...";
        }

        public static string Fit(string text, int width, bool alignRight = false)
        {
            string t = Truncate(text, width);
            return alignRight ? t.PadLeft(width) : t.PadRight(width);
        }

        public static string Center(string text, int width)
        {
            string t = Truncate(text, width);
            int left = (width - t.Length) / 2;
            return new string(' ', left) + t + new string(' ', width - t.Length - left);
        }

        public static string FormatTime(double seconds) => TimeFormat.Format(seconds);
        public static string FormatTime(double seconds, double reference) => TimeFormat.Format(seconds, reference);

        private static string MoveTo(int row, int col) => $"{Esc}{row};{col}H";

        // ---- app lifecycle ----

        private static bool _appStarted;

        // switch to a separate screen buffer (like vim does) so the user's cmd history is restored on exit
        public static void BeginApp()
        {
            if (!Fancy || _appStarted) return;
            _appStarted = true;
            Console.Write($"{Esc}?1049h{Esc}?25l{Esc}2J{Esc}H");
            Console.CancelKeyPress += (_, _) => EndApp(); // Ctrl+C still leaves cmd in a clean state
        }

        public static void EndApp()
        {
            if (!_appStarted) return;
            _appStarted = false;
            Console.Write($"{Reset}{Esc}?25h{Esc}?1049l");
        }

        // ---- keyboard ----

        // waits for a key; returns null after timeoutMs (used to refresh the mini player). -1 = wait forever
        public static ConsoleKeyInfo? ReadKey(int timeoutMs)
        {
            if (timeoutMs < 0) return Console.ReadKey(intercept: true);

            long start = Environment.TickCount64;
            while (!Console.KeyAvailable)
            {
                if (Environment.TickCount64 - start >= timeoutMs) return null;
                Thread.Sleep(15);
            }
            return Console.ReadKey(intercept: true);
        }

        // fancy screens refresh twice per second (live mini player), plain ones only on key press
        public static int RefreshMs => Fancy ? 500 : -1;

        // ---- notices ("Added X to Y") ----

        private static string? _notice;
        private static bool _noticeIsError;
        private static long _noticeTime;

        public static void Notify(string message, bool error = false)
        {
            _notice = message;
            _noticeIsError = error;
            _noticeTime = Environment.TickCount64;
        }

        // fancy: notice stays visible for a few seconds; plain: shown once
        public static (string Text, bool IsError)? TakeNotice()
        {
            if (_notice == null) return null;
            var result = (_notice, _noticeIsError);
            if (!Fancy || Environment.TickCount64 - _noticeTime > 3500)
                _notice = null;
            return result;
        }

        // ---- hints / key help ----

        public static void AppendHint(StringBuilder sb, string key, string label)
        {
            sb.Append(Bg(Accent)).Append(Fg(KeyText)).Append(' ').Append(key).Append(' ')
              .Append(Reset).Append(Fg(Muted)).Append(' ').Append(label).Append("  ");
        }

        private static int HintWidth(string key, string label) => key.Length + label.Length + 5;

        // splits hints over as many lines as needed to fit the width
        public static List<string> LayoutHints(int maxWidth, IEnumerable<(string Key, string Label)> hints)
        {
            var lines = new List<string>();
            var current = new StringBuilder();
            int used = 0;
            foreach (var (key, label) in hints)
            {
                int w = HintWidth(key, label);
                if (used > 0 && used + w > maxWidth)
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    used = 0;
                }
                AppendHint(current, key, label);
                used += w;
            }
            if (used > 0) lines.Add(current.ToString());
            return lines;
        }

        // ---- shared screen parts ----

        // "♫ SYNTH » Title ............ right text" + gradient rule
        public static void AppendHeader(Frame f, string title, string right = "")
        {
            int cw = f.ContentWidth;
            string logo = "♫ SYNTH";
            string sep = " » ";
            string rightText = Truncate(right, Math.Max(0, cw / 3));
            string titleText = Truncate(title, Math.Max(0, cw - logo.Length - sep.Length - rightText.Length - 2));
            int gap = cw - logo.Length - sep.Length - titleText.Length - rightText.Length;

            f.Blank();
            f.Indent().Append(Bold);
            AppendGradient(f.Line, logo);
            f.Append(NoBold).Append(Fg(Faint)).Append(sep)
             .Append(Fg(Text)).Append(Bold).Append(titleText).Append(NoBold)
             .Append(new string(' ', Math.Max(0, gap)))
             .Append(Fg(Muted)).Append(rightText);
            f.EndLine();

            f.Indent();
            AppendGradient(f.Line, new string('─', cw));
            f.EndLine();
        }

        // how many rows AppendFooter will use, so screens can size their lists
        public static int FooterRows(Frame f, List<string> hintLines) =>
            2 + hintLines.Count + (Player?.GetCurrentSong() != null ? 1 : 0);

        // bottom of the screen: rule, mini player, status/notice line, key hints
        public static void AppendFooter(Frame f, List<string> hintLines, string status = "")
        {
            int cw = f.ContentWidth;
            status = Truncate(status, cw);
            f.PadTo(f.Height - FooterRows(f, hintLines));

            f.Indent().Append(Fg(Faint)).Append(new string('─', cw));
            f.EndLine();

            AppendMiniPlayer(f);

            var notice = TakeNotice();
            string noticeText = notice == null ? "" : Truncate("• " + notice.Value.Text, Math.Max(0, cw - status.Length - 2));
            f.Indent().Append(Fg(Muted)).Append(status)
             .Append(new string(' ', Math.Max(0, cw - status.Length - noticeText.Length)))
             .Append(Fg(notice?.IsError == true ? Bad : Good)).Append(noticeText);
            f.EndLine();

            foreach (string line in hintLines)
            {
                f.Indent().Append(line);
                f.EndLine();
            }
        }

        // one line: "♪ Title · Artist        ► 01:23 ────■────── 03:45"
        public static void AppendMiniPlayer(Frame f)
        {
            Song? song = Player?.GetCurrentSong();
            if (song == null || Player == null) return;

            int cw = f.ContentWidth;
            double duration = Math.Max(1, song.Duration);
            double position = Player.GetCurrentSongPosition();
            int filled;

            string icon = Player.Playing ? "►" : Player.IsPaused ? "‖" : "■";
            var iconColor = Player.Playing ? Good : Player.IsPaused ? Warn : Bad;
            int barLength = Math.Clamp(cw / 5, 6, 24);
            string times = $" {FormatTime(position, duration)} ";
            string total = $" {FormatTime(duration)}";
            int rightWidth = 2 + times.Length + barLength + total.Length;

            string info = $"{song.Title} · {string.Join(", ", song.Artists)}";
            string infoText = Truncate(info, Math.Max(0, cw - rightWidth - 4));

            f.Indent().Append(Fg(Accent)).Append("♪ ").Append(Fg(Text)).Append(infoText)
             .Append(new string(' ', Math.Max(1, cw - 2 - infoText.Length - rightWidth)))
             .Append(Fg(iconColor)).Append(icon).Append(' ')
             .Append(Fg(Muted)).Append(times);

            filled = (int)Math.Round(Math.Clamp(position / duration, 0, 1) * (barLength - 1));
            for (int i = 0; i < barLength; i++)
            {
                if (i < filled) f.Append(Fg(Gradient(i / (double)barLength))).Append('─');
                else if (i == filled) f.Append(Fg(Text)).Append('■');
                else f.Append(Fg(Faint)).Append('─');
            }
            f.Append(Fg(Muted)).Append(total);
            f.EndLine();
        }

        // ---- dialogs ----

        // asks for a line of text; returns null when cancelled with Esc
        public static string? Prompt(string title, string label, string initial = "")
        {
            if (!Fancy)
            {
                Console.Clear();
                Console.Write($"{label} (Enter confirms, Esc cancels): ");
                return ReadLinePlain(initial);
            }

            string text = initial;
            const int maxLength = 60;
            label = Truncate(label, DialogInner);
            while (true)
            {
                var layout = DrawDialog(title, new List<(string, int)>
                {
                    (Fg(Muted) + label, label.Length),
                    ("", 0),
                    (FieldPlaceholder, 0), // replaced by the input field below
                    ("", 0),
                    (HintsInDialog(("Enter", "OK"), ("Esc", "Cancel")), "Enter".Length + "Esc".Length + "OK".Length + "Cancel".Length + 10),
                }, out int fieldRow, out int fieldCol, out int fieldWidth);

                // draw input field and place the real (blinking) cursor at the end of the text
                string visible = text.Length >= fieldWidth ? text[^(fieldWidth - 1)..] : text;
                var sb = new StringBuilder(layout);
                sb.Append(MoveTo(fieldRow, fieldCol)).Append(Bg(FieldBg)).Append(Fg(Text))
                  .Append(visible.PadRight(fieldWidth)).Append(Reset)
                  .Append(MoveTo(fieldRow, fieldCol + visible.Length)).Append($"{Esc}?25h");
                Console.Write(sb.ToString());

                ConsoleKeyInfo key = Console.ReadKey(intercept: true);
                Console.Write($"{Esc}?25l");

                if (key.Key == ConsoleKey.Escape) return null;
                if (key.Key == ConsoleKey.Enter) return text;
                if (key.Key == ConsoleKey.Backspace)
                {
                    if (text.Length > 0) text = text[..^1];
                }
                else if (!char.IsControl(key.KeyChar) && text.Length < maxLength)
                {
                    text += key.KeyChar;
                }
            }
        }

        // yes/no question; only Y confirms
        public static bool Confirm(string title, string message, string yesLabel = "Yes")
        {
            if (!Fancy)
            {
                Console.Clear();
                Console.Write($"{message} (Y/N): ");
                return Console.ReadKey(intercept: true).Key == ConsoleKey.Y;
            }

            message = Truncate(message, DialogInner);
            var buttons = new StringBuilder();
            buttons.Append(Bg(Bad)).Append(Fg(KeyText)).Append(" Y ").Append(Bg(DialogBg)).Append(Fg(Text)).Append(' ').Append(yesLabel).Append("   ")
                   .Append(Bg(Accent)).Append(Fg(KeyText)).Append(" N ").Append(Bg(DialogBg)).Append(Fg(Text)).Append(" Cancel");

            string layout = DrawDialog(title, new List<(string, int)>
            {
                (Fg(Text) + message, message.Length),
                ("", 0),
                (buttons.ToString(), 3 + 1 + yesLabel.Length + 3 + 3 + 7),
            }, out _, out _, out _);
            Console.Write(layout);

            return Console.ReadKey(intercept: true).Key == ConsoleKey.Y;
        }

        private const string FieldPlaceholder = "\0field";

        private static string HintsInDialog(params (string Key, string Label)[] hints)
        {
            var sb = new StringBuilder();
            foreach (var (key, label) in hints)
                sb.Append(Bg(Accent)).Append(Fg(KeyText)).Append(' ').Append(key).Append(' ')
                  .Append(Bg(DialogBg)).Append(Fg(Muted)).Append(' ').Append(label).Append("  ");
            return sb.ToString();
        }

        private static int DialogBoxWidth => Math.Clamp(Width - 4, 20, 60);
        private static int DialogInner => DialogBoxWidth - 4;

        // draws a centred box on top of the current screen; body lines are (content, visible width)
        private static string DrawDialog(string title, List<(string Content, int Width)> body,
            out int fieldRow, out int fieldCol, out int fieldWidth)
        {
            int width = Width, height = Height;
            int boxWidth = DialogBoxWidth;
            int inner = boxWidth - 4;
            int left = (width - boxWidth) / 2 + 1;
            int top = Math.Max(1, (height - body.Count - 4) / 2);
            string bg = Bg(DialogBg);
            string border = Fg(Accent);
            fieldRow = fieldCol = fieldWidth = 0;

            var sb = new StringBuilder();
            string titleText = Truncate(title, boxWidth - 6);
            sb.Append(MoveTo(top, left)).Append(bg).Append(border).Append("┌─ ").Append(Bold).Append(Fg(Text)).Append(titleText)
              .Append(NoBold).Append(border).Append(' ').Append(new string('─', boxWidth - 5 - titleText.Length)).Append('┐');

            int row = top + 1;
            var lines = new List<(string Content, int Width)> { ("", 0) };
            lines.AddRange(body);
            lines.Add(("", 0));

            foreach (var (content, visibleWidth) in lines)
            {
                sb.Append(MoveTo(row, left)).Append(bg).Append(border).Append("│ ");
                if (content == FieldPlaceholder)
                {
                    fieldRow = row;
                    fieldCol = left + 2;
                    fieldWidth = inner;
                    sb.Append(new string(' ', inner));
                }
                else
                {
                    sb.Append(content).Append(bg).Append(new string(' ', Math.Max(0, inner - Math.Min(visibleWidth, inner))));
                }
                sb.Append(bg).Append(border).Append(" │");
                row++;
            }

            sb.Append(MoveTo(row, left)).Append(bg).Append(border).Append('└').Append(new string('─', boxWidth - 2)).Append('┘').Append(Reset);
            return sb.ToString();
        }

        private static string? ReadLinePlain(string initial)
        {
            string text = initial;
            Console.Write(text);
            while (true)
            {
                ConsoleKeyInfo key = Console.ReadKey(intercept: true);
                if (key.Key == ConsoleKey.Escape) return null;
                if (key.Key == ConsoleKey.Enter) return text;
                if (key.Key == ConsoleKey.Backspace)
                {
                    if (text.Length > 0)
                    {
                        text = text[..^1];
                        Console.Write("\b \b");
                    }
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    text += key.KeyChar;
                    Console.Write(key.KeyChar);
                }
            }
        }
    }

    // One screen "frame": lines are collected first and then written in a single Console.Write.
    // The cursor jumps to the top-left and every line is overwritten, so there is no flicker,
    // and lines beyond the window height are dropped so the console never scrolls.
    internal sealed class Frame
    {
        private static int _lastWidth = -1, _lastHeight = -1;

        private readonly List<string> _lines = new();

        public int Width { get; }
        public int Height { get; }
        public int ContentWidth { get; }
        public string Pad { get; }
        public StringBuilder Line { get; } = new();

        public Frame(int maxContentWidth = 100)
        {
            Width = Ui.Width;
            Height = Ui.Height;
            ContentWidth = Math.Max(10, Math.Min(Width - 4, maxContentWidth));
            Pad = new string(' ', Math.Max(0, (Width - ContentWidth) / 2));
        }

        public int Row => _lines.Count;

        public Frame Append(string text) { Line.Append(text); return this; }
        public Frame Append(char c) { Line.Append(c); return this; }
        public Frame Indent() => Append(Pad);

        public void EndLine()
        {
            _lines.Add(Line.ToString());
            Line.Clear();
        }

        public void Blank(int count = 1)
        {
            for (int i = 0; i < count; i++) EndLine();
        }

        public void PadTo(int row)
        {
            while (_lines.Count < row) EndLine();
        }

        public void Present()
        {
            if (Line.Length > 0) EndLine();

            var sb = new StringBuilder(8192);
            if (Width != _lastWidth || Height != _lastHeight)
            {
                sb.Append(Ui.Esc).Append("2J"); // window resized: wipe everything once
                _lastWidth = Width;
                _lastHeight = Height;
            }

            sb.Append(Ui.Esc).Append('H');
            int count = Math.Min(_lines.Count, Height);
            for (int i = 0; i < count; i++)
            {
                sb.Append(_lines[i]).Append(Ui.Reset).Append(Ui.Esc).Append('K');
                if (i < count - 1) sb.Append("\r\n");
            }
            // clear below and park the cursor top-left, so stray Console.WriteLine output gets overwritten
            sb.Append(Ui.Reset).Append(Ui.Esc).Append('J').Append(Ui.Esc).Append('H');
            Console.Write(sb.ToString());
        }
    }
}
