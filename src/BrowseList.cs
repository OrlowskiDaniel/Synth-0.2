using System;
using System.Collections.Generic;
using System.Linq;

namespace Synth
{
    // A scrollable, searchable list screen used by every menu (songs, playlists, ...).
    // Each item is shown as columns, e.g. [title, artist, duration].
    internal static class BrowseList
    {
        private const int PlainItemsPerPage = 18;

        public static void Show<T>(
            string title,
            Func<string, List<T>> getFilteredItems,
            Func<T, string[]> getColumns,
            Func<T, bool> onSelect,
            string selectLabel = "Select",
            Action<T, ConsoleKey>? onAction = null,
            (string Key, string Label)[]? actionHints = null,
            Action<ConsoleKey>? onEmptyAction = null,
            string emptyMessage = "Nothing here yet.")
        {
            string query = "";
            string queryBeforeSearch = "";
            bool searching = false;
            int selectedIndex = 0;
            actionHints ??= Array.Empty<(string, string)>();

            while (true)
            {
                List<T> items = getFilteredItems(query);
                selectedIndex = items.Count == 0 ? 0 : Math.Clamp(selectedIndex, 0, items.Count - 1);

                var hints = BuildHints(searching, query, selectLabel, actionHints, items.Count > 0);
                int perPage = Ui.Fancy
                    ? DrawFancy(title, items, getColumns, selectedIndex, query, searching, hints, emptyMessage)
                    : DrawPlain(title, items, getColumns, selectedIndex, query, searching, hints, emptyMessage);

                ConsoleKeyInfo? maybeKey = Ui.ReadKey(Ui.RefreshMs);
                if (maybeKey == null) continue; // timeout: redraw (mini player time)
                ConsoleKeyInfo key = maybeKey.Value;

                // ---- typing a search: the list filters live ----
                if (searching)
                {
                    if (key.Key == ConsoleKey.Escape) { query = queryBeforeSearch; searching = false; }
                    else if (key.Key == ConsoleKey.Enter) searching = false;
                    else if (key.Key == ConsoleKey.UpArrow) selectedIndex--;
                    else if (key.Key == ConsoleKey.DownArrow) selectedIndex++;
                    else if (key.Key == ConsoleKey.Backspace) { if (query.Length > 0) query = query[..^1]; selectedIndex = 0; }
                    else if (!char.IsControl(key.KeyChar)) { query += key.KeyChar; selectedIndex = 0; }
                    continue;
                }

                char c = char.ToLowerInvariant(key.KeyChar);
                if (key.Key == ConsoleKey.Escape)
                {
                    // first Esc clears an active filter, second one goes back
                    if (query.Length > 0) { query = ""; selectedIndex = 0; continue; }
                    return;
                }

                if (key.Key == ConsoleKey.UpArrow || c == 'w')
                    selectedIndex--;
                else if (key.Key == ConsoleKey.DownArrow || c == 's')
                    selectedIndex++;
                else if (key.Key == ConsoleKey.LeftArrow || c == 'a')
                    selectedIndex -= perPage;
                else if (key.Key == ConsoleKey.RightArrow || c == 'd')
                    selectedIndex += perPage;
                else if (key.Key == ConsoleKey.Home)
                    selectedIndex = 0;
                else if (key.Key == ConsoleKey.End)
                    selectedIndex = items.Count - 1;
                else if (key.Key == ConsoleKey.Oem5 || key.KeyChar == '\\' || key.KeyChar == '/')
                {
                    queryBeforeSearch = query;
                    searching = true;
                }
                else if (key.Key == ConsoleKey.Tab && Ui.Player?.GetCurrentSong() != null)
                    NowPlayingScreen.Show(Ui.Player);
                else if (key.Key == ConsoleKey.Enter && items.Count > 0)
                {
                    if (onSelect(items[selectedIndex]))
                        return;
                }
                else if (items.Count > 0 && onAction != null)
                    onAction(items[selectedIndex], key.Key);
                else if (items.Count == 0 && onEmptyAction != null)
                    onEmptyAction(key.Key);
            }
        }

        private static List<(string Key, string Label)> BuildHints(bool searching, string query, string selectLabel,
            (string Key, string Label)[] actionHints, bool hasItems)
        {
            if (searching)
                return new() { ("Type", "Filter"), ("↑↓", "Move"), ("Enter", "Done"), ("Esc", "Cancel") };

            var hints = new List<(string, string)>();
            if (hasItems)
            {
                hints.Add(("↑↓", "Move"));
                hints.Add(("←→", "Page"));
                hints.Add(("Enter", selectLabel));
            }
            hints.Add(("\\", "Search"));
            hints.AddRange(actionHints);
            if (Ui.Player?.GetCurrentSong() != null)
                hints.Add(("Tab", "Now playing"));
            hints.Add(("Esc", query.Length > 0 ? "Clear filter" : "Back"));
            return hints;
        }

        // ----------------------------
        // FANCY (escape codes)
        // ----------------------------

        // returns the number of items per page for this window size
        private static int DrawFancy<T>(string title, List<T> items, Func<T, string[]> getColumns, int selectedIndex,
            string query, bool searching, List<(string Key, string Label)> hints, string emptyMessage)
        {
            var f = new Frame(110);
            int cw = f.ContentWidth;
            List<string> hintLines = Ui.LayoutHints(cw, hints);

            // header (3 rows) + search (1) + blank (1) + footer
            int perPage = Math.Max(1, f.Height - 5 - Ui.FooterRows(f, hintLines) - 1);
            int page = selectedIndex / perPage;
            int pageCount = Math.Max(1, (items.Count + perPage - 1) / perPage);

            Ui.AppendHeader(f, title, $"{items.Count} item{(items.Count == 1 ? "" : "s")}");

            // ---- search bar ----
            f.Indent();
            if (searching)
            {
                f.Append(Ui.Fg(Ui.Accent)).Append(Ui.Bold).Append("Search: ").Append(Ui.NoBold)
                 .Append(Ui.Bg(Ui.FieldBg)).Append(Ui.Fg(Ui.Text))
                 .Append(Ui.Fit(TailFit(query, Math.Min(40, cw - 10) - 1) + "_", Math.Min(40, cw - 10)));
            }
            else if (query.Length > 0)
            {
                f.Append(Ui.Fg(Ui.Muted)).Append("Filter: ").Append(Ui.Fg(Ui.Accent)).Append(Ui.Truncate(query, cw - 30))
                 .Append(Ui.Fg(Ui.Faint)).Append("   (\\ edit, Esc clear)");
            }
            else
            {
                f.Append(Ui.Fg(Ui.Faint)).Append("Press \\ to search");
            }
            f.EndLine();
            f.Blank();

            // ---- items ----
            if (items.Count == 0)
            {
                f.Blank();
                f.Indent().Append(Ui.Fg(Ui.Muted)).Append(Ui.Center(query.Length > 0 ? $"No matches for \"{query}\"" : emptyMessage, cw));
                f.EndLine();
            }
            else
            {
                int start = page * perPage;
                int end = Math.Min(start + perPage, items.Count);
                var rows = new List<string[]>();
                for (int i = start; i < end; i++) rows.Add(getColumns(items[i]));

                int numberWidth = Math.Max(2, items.Count.ToString().Length);
                int available = cw - 2 - numberWidth - 2;
                int[] widths = ColumnWidths(rows, available);

                for (int r = 0; r < rows.Count; r++)
                {
                    int index = start + r;
                    bool selected = index == selectedIndex;
                    string rowBg = selected ? Ui.Bg(Ui.Selection) : "";

                    f.Indent().Append(rowBg);
                    f.Append(selected ? Ui.Fg(Ui.Accent) + Ui.Bold + "► " + Ui.NoBold : "  ");
                    f.Append(Ui.Fg(selected ? Ui.Muted : Ui.Faint)).Append((index + 1).ToString().PadLeft(numberWidth)).Append("  ");

                    for (int col = 0; col < widths.Length; col++)
                    {
                        string cell = col < rows[r].Length ? rows[r][col] : "";
                        bool last = col == widths.Length - 1 && widths.Length > 1;
                        var color = col == 0 ? Ui.Text : Ui.Muted;
                        if (selected && col == 0) f.Append(Ui.Bold);
                        AppendCell(f, cell, widths[col], color, query, last);
                        if (selected && col == 0) f.Append(Ui.NoBold);
                        if (col < widths.Length - 1) f.Append("  ");
                    }
                    f.EndLine();
                }
            }

            // ---- footer ----
            string status = $"Page {page + 1}/{pageCount}";
            string dots = PageDots(page, pageCount);
            if (status.Length + 2 + dots.Length <= cw / 2) status += "  " + dots; // dots only if there's room
            Ui.AppendFooter(f, hintLines, status);
            f.Present();
            return perPage;
        }

        // splits the row width between columns: last column (duration etc.) fits its content,
        // the first column gets the biggest share
        private static int[] ColumnWidths(List<string[]> rows, int available)
        {
            int count = Math.Max(1, rows.Max(r => r.Length));
            if (count == 1) return new[] { available };

            int gaps = 2 * (count - 1);
            int lastWidth = Math.Min(14, rows.Max(r => r.Length == count ? r[^1].Length : 0));
            int rest = Math.Max(count - 1, available - gaps - lastWidth);
            var widths = new int[count];
            widths[^1] = lastWidth;

            if (count == 2)
            {
                widths[0] = rest;
            }
            else
            {
                widths[0] = rest * 55 / 100;
                int middle = rest - widths[0];
                for (int i = 1; i < count - 1; i++)
                    widths[i] = middle / (count - 2) + (i == 1 ? middle % (count - 2) : 0);
            }
            return widths;
        }

        // writes a padded cell and highlights the part that matches the search query
        private static void AppendCell(Frame f, string text, int width, (int R, int G, int B) color, string query, bool alignRight)
        {
            string fitted = Ui.Fit(text, width, alignRight);
            string baseColor = Ui.Fg(color);
            int match = query.Length > 0 ? fitted.IndexOf(query, StringComparison.OrdinalIgnoreCase) : -1;

            if (match < 0)
            {
                f.Append(baseColor).Append(fitted);
                return;
            }

            f.Append(baseColor).Append(fitted[..match])
             .Append(Ui.Fg(Ui.Accent)).Append(Ui.Underline).Append(fitted.Substring(match, query.Length)).Append(Ui.NoUnderline)
             .Append(baseColor).Append(fitted[(match + query.Length)..]);
        }

        private static string PageDots(int page, int pageCount)
        {
            if (pageCount <= 1 || pageCount > 20) return "";
            return string.Concat(Enumerable.Range(0, pageCount).Select(i => i == page ? "■ " : "· ")).TrimEnd();
        }

        private static string TailFit(string text, int width) =>
            width <= 0 ? "" : text.Length <= width ? text : text[^width..];

        // ----------------------------
        // PLAIN (no escape codes)
        // ----------------------------

        private static int DrawPlain<T>(string title, List<T> items, Func<T, string[]> getColumns, int selectedIndex,
            string query, bool searching, List<(string Key, string Label)> hints, string emptyMessage)
        {
            int perPage = PlainItemsPerPage;
            int page = selectedIndex / perPage;
            int pageCount = Math.Max(1, (items.Count + perPage - 1) / perPage);

            Console.Clear();
            Console.WriteLine($"-- {title} --");
            if (searching) Console.WriteLine($"Search: {query}_");
            else Console.WriteLine(string.IsNullOrEmpty(query) ? "Search: (off)" : $"Search: {query}");
            Console.WriteLine();

            if (items.Count == 0)
            {
                Console.WriteLine(string.IsNullOrEmpty(query) ? emptyMessage : "No matching items.");
            }
            else
            {
                int start = page * perPage;
                int end = Math.Min(start + perPage, items.Count);
                for (int i = start; i < end; i++)
                {
                    string row = $"{i + 1,3}. {string.Join("  |  ", getColumns(items[i]))}";
                    if (i == selectedIndex)
                    {
                        Console.BackgroundColor = ConsoleColor.DarkCyan;
                        Console.ForegroundColor = ConsoleColor.White;
                        Console.WriteLine($"> {row}");
                        Console.ResetColor();
                    }
                    else
                    {
                        Console.WriteLine($"  {row}");
                    }
                }
            }

            Console.WriteLine($"\nPage {page + 1} / {pageCount}  |  {items.Count} item(s)");
            var notice = Ui.TakeNotice();
            if (notice != null) Console.WriteLine($"* {notice.Value.Text}");
            // arrow symbols may not exist in the plain console code page
            Console.WriteLine(string.Join("   ", hints.Select(h =>
                $"{h.Key.Replace("↑↓", "W/S/Up/Down").Replace("←→", "A/D/Left/Right")}: {h.Label}")));
            return perPage;
        }
    }
}
