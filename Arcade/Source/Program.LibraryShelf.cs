using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class LibraryShelf : UserControl
    {
        private readonly Panel viewport = new Panel { Dock = DockStyle.Fill };
        private readonly VScrollBar scroll = new LibraryScrollBar { Dock = DockStyle.Right, TabStop = false };
        private readonly Label empty = GLabel("", 13f, GFog);
        private readonly System.Windows.Forms.Timer artwork = new System.Windows.Forms.Timer { Interval = 24 };
        private readonly Dictionary<int, Poster> visible = new Dictionary<int, Poster>();
        private readonly Stack<Poster> spare = new Stack<Poster>();
        private readonly Queue<Poster> pending = new Queue<Poster>();
        private readonly Dictionary<Poster, int> artworkWidths = new Dictionary<Poster, int>();
        private IReadOnlyList<Entry> entries = Array.Empty<Entry>();
        private readonly Dictionary<Entry, int> positions = new Dictionary<Entry, int>();
        private Func<Entry, string> status = _ => "";
        private Func<Entry, bool> favorite = _ => false;
        private Entry current;
        private int columns = 1;
        private string[] sections;
        private readonly List<ShelfRow> rows = new List<ShelfRow>();
        private readonly Dictionary<int, Label> headings = new Dictionary<int, Label>();
        private readonly Stack<Label> spareHeadings = new Stack<Label>();
        private (IReadOnlyList<Entry> Entries, string[] Sections, int Columns, int Row, int Heading) rowsFor;
        private int headingSize;
        private int contentHeight;

        private struct ShelfRow
        {
            internal int First, Count, Top, SectionTotal;
            internal string Heading;
        }
        private int rowSize = 1;
        private int wheelRemainder;
        private int preferredColumn = -1;
        private bool scrollBarRequested = true;
        private bool layingOut;
        private bool reading;
        private Poster loadingCard;
        private int loadingWidth;
        private CancellationTokenSource loadingCancellation;

        public event Action<Entry> Selected;
        public event Action ActivateSelection;
        public IReadOnlyList<Entry> Entries => entries;
        public IEnumerable<Poster> Cards => visible.OrderBy(pair => pair.Key).Select(pair => pair.Value);
        public bool Compact { get; set; }
        public int ScrollOffset => scroll.Value;
        public void RestoreScrollOffset(int offset) => SetScroll(offset);
        public void Reveal(Entry entry)
        {
            if (entry != null && positions.TryGetValue(entry, out int index)) GoTo(index);
        }

        public void EnsureVisible(Entry entry)
        {
            if (entry != null && positions.TryGetValue(entry, out int index)) ScrollToIndex(index);
        }

        public void FocusSelection()
        {
            if (current != null && positions.TryGetValue(current, out int index))
            {
                ScrollToIndex(index);
                if (visible.TryGetValue(index, out Poster card) && card.Focus()) return;
            }
            Focus();
        }
        private int layoutDpi;

        public LibraryShelf()
        {
            DoubleBuffered = true;
            TabStop = true;
            AccessibleName = "Biblioteca de juegos";
            AccessibleRole = AccessibleRole.List;
            BackColor = GBack;
            Controls.Add(viewport);
            Controls.Add(scroll);
            viewport.Controls.Add(empty);
            empty.Location = new Point(9, 15);
            empty.AutoSize = true;
            empty.Visible = false;
            viewport.Resize += (_, _) =>
            {
                empty.MaximumSize = new Size(Math.Max(1, viewport.ClientSize.Width - Px(24, Dpi(this))), 0);
                LayoutCards();
            };
            scroll.ValueChanged += (_, __) => LayoutCards();
            MouseWheel += (_, e) => ScrollWheel(e);
            viewport.MouseWheel += (_, e) => ScrollWheel(e);
            artwork.Tick += async (_, __) => await ReadVisibleArtworkAsync();
        }

        public void SetLayoutDpi(int dpi)
        {
            if (layoutDpi == dpi) return;
            layoutDpi = dpi;
            LayoutCards();
        }

        public void ShowEntries(IReadOnlyList<Entry> result, string message, Func<Entry, string> describe,
            Func<Entry, bool> isFavorite, bool immediateArt, Func<Entry, string> section = null)
        {
            string[] newSections = section == null ? null : result.Select(section).ToArray();
            bool sameEntries = entries.Count == result.Count && entries.SequenceEqual(result) &&
                (sections == newSections || sections != null && newSections != null && sections.SequenceEqual(newSections));
            sections = newSections;
            if (!sameEntries)
            {
                foreach (int i in visible.Keys.ToArray()) Release(i);
                preferredColumn = -1;
                wheelRemainder = 0;
            }
            entries = result;
            positions.Clear();
            for (int i = 0; i < result.Count; i++) positions[result[i]] = i;
            status = describe;
            favorite = isFavorite;
            empty.Text = message;
            if (!sameEntries) scroll.Value = 0;
            else foreach (Poster card in visible.Values)
                card.RefreshPresentation(status(card.Game), Compact);
            LayoutCards();
            if (immediateArt)
                while (pending.Count > 0)
                {
                    Poster card = pending.Dequeue();
                    ApplyArtwork(card, ReadArtwork(card.Game, card.Width, CancellationToken.None, ArcadePerformanceEnabled), card.Width);
                }
        }

        public void SetSelected(Entry entry)
        {
            current = entry;
            foreach (Poster card in visible.Values)
            {
                card.SetPresentation(card.Game == entry, favorite(card.Game));
            }
        }

        public void MoveSelection(int columnDelta, int rowDelta, bool page = false)
        {
            if (entries.Count == 0) return;
            int currentIndex = current != null && positions.TryGetValue(current, out int index) ? index : -1;
            if (currentIndex < 0)
            {
                GoTo(rowDelta < 0 || columnDelta < 0 ? entries.Count - 1 : 0);
                return;
            }
            int row = RowOf(currentIndex);
            int positionInRow = currentIndex - rows[row].First;
            if (columnDelta != 0)
            {
                preferredColumn = -1;
                int start = rows[row].First;
                int end = start + rows[row].Count - 1;
                GoTo(Math.Max(start, Math.Min(end, currentIndex + columnDelta)));
                return;
            }
            if (preferredColumn < 0) preferredColumn = positionInRow;
            int step = page ? Math.Max(1, viewport.Height / rowSize - 1) : 1;
            int targetRow = Math.Max(0, Math.Min(row + rowDelta * step, rows.Count - 1));
            if (row == targetRow) return;
            GoTo(rows[targetRow].First + Math.Min(rows[targetRow].Count - 1, preferredColumn));
        }

        private int RowOf(int index)
        {
            BuildRows();
            int low = 0, high = rows.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (rows[middle].First <= index) low = middle;
                else high = middle - 1;
            }
            return low;
        }

        // Rows start again at each section, so their position is a table instead of a division.
        private void BuildRows()
        {
            var key = (entries, sections, columns, rowSize, headingSize);
            if (rowsFor.Equals(key)) return;
            rowsFor = key;
            rows.Clear();
            int top = 0;
            for (int start = 0; start < entries.Count;)
            {
                int end = entries.Count;
                if (sections != null)
                    for (end = start + 1; end < entries.Count &&
                        String.Equals(sections[end], sections[start], StringComparison.CurrentCultureIgnoreCase);) end++;
                if (sections != null) top += headingSize;
                for (int first = start; first < end; first += columns)
                {
                    rows.Add(new ShelfRow
                    {
                        First = first, Count = Math.Min(columns, end - first), Top = top,
                        Heading = sections != null && first == start ? sections[start] : null, SectionTotal = end - start
                    });
                    top += rowSize;
                }
                start = end;
            }
            contentHeight = top;
        }

        private void LayoutHeadings(int firstRow, int lastRow, int left, int offset, int dpi)
        {
            foreach (int row in headings.Keys.Where(row => row < firstRow || row > lastRow || row >= rows.Count || rows[row].Heading == null).ToArray())
            {
                Label old = headings[row];
                headings.Remove(row);
                old.Visible = false;
                spareHeadings.Push(old);
            }
            for (int row = firstRow; row <= lastRow && row < rows.Count; row++)
            {
                if (rows[row].Heading == null) continue;
                if (!headings.TryGetValue(row, out Label label))
                {
                    if (spareHeadings.Count > 0) label = spareHeadings.Pop();
                    else
                    {
                        label = GLabel("", 12f, GInk, bold: true);
                        label.BackColor = GBack;
                        label.MouseWheel += (_, e) => ScrollWheel(e);
                        viewport.Controls.Add(label);
                    }
                    headings[row] = label;
                }
                label.ForeColor = GInk;
                label.Text = rows[row].Heading + "   ·   " + rows[row].SectionTotal.ToString("N0");
                label.AccessibleName = rows[row].Heading + ", " + rows[row].SectionTotal.ToString("N0") + " fichas";
                label.SetBounds(left, rows[row].Top - headingSize - offset, Math.Max(1, viewport.ClientSize.Width - left), headingSize - Px(4, dpi));
                label.Visible = true;
            }
        }

        private void ScrollToIndex(int next)
        {
            ShelfRow row = rows[RowOf(next)];
            int top = row.Top;
            if (top < scroll.Value + (row.Heading == null ? 0 : headingSize)) SetScroll(top - (row.Heading == null ? 0 : headingSize));
            else if (top + rowSize > scroll.Value + viewport.Height)
                SetScroll(rowSize > viewport.Height ? top : top + rowSize - viewport.Height);
        }

        private void GoTo(int next)
        {
            ScrollToIndex(next);
            Selected?.Invoke(entries[next]);
            if (visible.TryGetValue(next, out Poster card)) card.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Left: MoveSelection(-1, 0); return true;
                case Keys.Right: MoveSelection(1, 0); return true;
                case Keys.Up: MoveSelection(0, -1); return true;
                case Keys.Down: MoveSelection(0, 1); return true;
                case Keys.PageUp: MoveSelection(0, -1, true); return true;
                case Keys.PageDown: MoveSelection(0, 1, true); return true;
                case Keys.Home: preferredColumn = -1; if (entries.Count > 0) GoTo(0); return true;
                case Keys.End: preferredColumn = -1; if (entries.Count > 0) GoTo(entries.Count - 1); return true;
                case Keys.Enter: if (current != null && positions.ContainsKey(current)) ActivateSelection?.Invoke(); return true;
                default: return base.ProcessCmdKey(ref msg, keyData);
            }
        }

        private void ScrollWheel(MouseEventArgs e)
        {
            if (e is HandledMouseEventArgs handled)
            {
                if (handled.Handled) return;
                handled.Handled = true;
            }
            wheelRemainder += e.Delta;
            int detents = wheelRemainder / 120;
            wheelRemainder %= 120;
            int lines = SystemInformation.MouseWheelScrollLines;
            int distance = lines < 0 ? viewport.Height : Math.Max(1, rowSize / 3) * lines;
            SetScroll(scroll.Value - detents * distance);
        }

        private void SetScroll(int target)
        {
            int bottom = Math.Max(0, scroll.Maximum - scroll.LargeChange + 1);
            scroll.Value = Math.Max(0, Math.Min(target, bottom));
        }

        private void LayoutCards()
        {
            if (layingOut || IsDisposed || viewport.Width <= 0 || viewport.Height <= 0) return;
            layingOut = true;
            bool layoutAgain = false;
            try
            {
                int dpi = layoutDpi > 0 ? layoutDpi : Dpi(this);
                int gap = Px(Compact ? 5 : 12, dpi);
                int available = Math.Max(1, viewport.ClientSize.Width - gap);
                int previousColumns = columns;
                columns = Compact ? 1 : Math.Max(1, available / Px(140, dpi));
                if (columns != previousColumns) preferredColumn = -1;
                int width = Math.Max(1, (available - (columns - 1) * gap) / columns);
                if (!Compact) width = Math.Min(width, Px(170, dpi));
                int gridWidth = columns * width + (columns - 1) * gap;
                int left = Compact ? 0 : Math.Max(0, (viewport.ClientSize.Width - gridWidth) / 2);
                int height = Compact ? Px(49, dpi) : (int)(width * 1.5) + Px(Poster.ArtworkFooterHeight + 1, dpi);
                if (loadingCancellation != null && (Compact || ThumbnailWidth(width) != loadingWidth))
                    loadingCancellation.Cancel();
                rowSize = Math.Max(1, height + gap);
                headingSize = Px(38, dpi);
                BuildRows();
                int totalHeight = contentHeight;
                bool needsScroll = totalHeight > viewport.Height;
                if (scrollBarRequested != needsScroll)
                {
                    scrollBarRequested = needsScroll;
                    scroll.Visible = needsScroll;
                    layoutAgain = true;
                }
                scroll.Enabled = needsScroll;
                scroll.LargeChange = Math.Max(1, viewport.Height);
                scroll.SmallChange = Math.Max(1, rowSize / 3);
                scroll.Maximum = Math.Max(0, totalHeight - 1);
                SetScroll(scroll.Value);
                int offset = scroll.Value;
                int firstRow = 0, lastRow = -1;
                if (rows.Count > 0)
                {
                    int low = 0, high = rows.Count - 1;
                    while (low < high)
                    {
                        int middle = (low + high) / 2;
                        if (rows[middle].Top + rowSize > offset) high = middle;
                        else low = middle + 1;
                    }
                    firstRow = lastRow = low;
                    while (lastRow + 1 < rows.Count && rows[lastRow + 1].Top - (rows[lastRow + 1].Heading == null ? 0 : headingSize) <= offset + viewport.Height) lastRow++;
                }
                int first = rows.Count == 0 ? 0 : rows[firstRow].First;
                int last = rows.Count == 0 ? 0 : rows[lastRow].First + rows[lastRow].Count;
                LayoutHeadings(firstRow, lastRow, left, offset, dpi);
                int cardRow = firstRow;
                empty.Visible = entries.Count == 0;
                foreach (int i in visible.Keys.Where(i => i < first || i >= last).ToArray())
                    Release(i);
                pending.Clear();
                for (int i = first; i < last; i++)
                {
                    if (!visible.TryGetValue(i, out Poster card))
                    {
                        card = spare.Count > 0 ? spare.Pop() : CreateCard(entries[i]);
                        card.Bind(entries[i], status(entries[i]), Compact);
                        card.SetPresentation(current == entries[i], favorite(entries[i]));
                        visible.Add(i, card);
                    }
                    if (artworkWidths.TryGetValue(card, out int artWidth) &&
                        (Compact || artWidth != ThumbnailWidth(width)))
                    {
                        card.ReleaseArtwork();
                        artworkWidths.Remove(card);
                    }
                    while (i >= rows[cardRow].First + rows[cardRow].Count) cardRow++;
                    card.SetBounds(left + (i - rows[cardRow].First) * (width + gap), rows[cardRow].Top - offset, width, height);
                    card.Visible = true;
                    if (!Compact && !card.ArtworkLoaded) pending.Enqueue(card);
                }
                artwork.Enabled = pending.Count > 0;
            }
            finally { layingOut = false; }
            if (layoutAgain) LayoutCards();
        }

        private Poster CreateCard(Entry entry)
        {
            Poster card = new Poster(entry) { TabStop = false };
            void Pick()
            {
                preferredColumn = -1;
                Selected?.Invoke(card.Game);
            }
            card.Click += (_, _) => Pick();
            card.MouseDown += (_, e) => { if (e.Button == MouseButtons.Right) Pick(); };
            card.MouseDoubleClick += (_, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                Pick();
                ActivateSelection?.Invoke();
            };
            card.MouseWheel += (_, e) => ScrollWheel(e);
            viewport.Controls.Add(card);
            return card;
        }

        private void Release(int i)
        {
            Poster card = visible[i];
            visible.Remove(i);
            if (ReferenceEquals(card, loadingCard))
                loadingCancellation?.Cancel();
            if (card.Focused && !Disposing) Focus();
            card.Visible = false;
            card.ReleaseArtwork();
            artworkWidths.Remove(card);
            spare.Push(card);
        }

        private async Task ReadVisibleArtworkAsync()
        {
            if (reading || IsDisposed) return;
            if (pending.Count == 0) { artwork.Stop(); return; }
            Poster card = pending.Dequeue();
            if (card.ArtworkLoaded) return;
            int version = card.ArtworkVersion;
            Entry game = card.Game;
            int width = card.Width;
            using var cancellation = new CancellationTokenSource();
            loadingCard = card;
            loadingWidth = ThumbnailWidth(width);
            loadingCancellation = cancellation;
            reading = true;
            try
            {
                var sprites = await Task.Run(() => ReadArtwork(game, width, cancellation.Token), cancellation.Token);
                if (!cancellation.IsCancellationRequested && !card.IsDisposed && card.ArtworkVersion == version)
                    ApplyArtwork(card, sprites, width);
                else { sprites.cover?.Dispose(); sprites.icon?.Dispose(); }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            finally
            {
                loadingCancellation = null;
                loadingCard = null;
                reading = false;
            }
        }

        private static (Image cover, Image icon) ReadArtwork(Entry game, int width, CancellationToken token, bool persist = true)
        {
            Image cover = null;
            try
            {
                cover = CachedPosterArt(game, width, token, persist);
                if (cover == null)
                {
                    token.ThrowIfCancellationRequested();
                    return (null, game.ownedOnly || IsAppsFolderEntry(game) ? null : LocalIcon(game));
                }
                return (cover, null);
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException ||
                ex is ExternalException || ex is UnauthorizedAccessException)
            {
                cover?.Dispose();
                return (null, null);
            }
        }

        private void ApplyArtwork(Poster card, (Image cover, Image icon) sprites, int width)
        {
            card.Art = sprites.cover;
            card.IconArt = sprites.icon;
            card.ArtworkLoaded = true;
            artworkWidths[card] = ThumbnailWidth(width);
            card.Invalidate();
        }

        public static string VerifyVirtualLayout()
        {
            Entry[] data = Enumerable.Range(1, 10000)
                .Select(i => new Entry { id = "prueba-" + i, title = "Juego " + i, system = "PC" }).ToArray();
            using LibraryShelf shelf = new LibraryShelf();
            var measurements = new List<string>();
            foreach (int dpi in new[] { 96, 144, 192, 288 })
            {
                shelf.layoutDpi = dpi;
                shelf.Size = new Size(960, 550);
                foreach (bool compact in new[] { false, true })
                {
                    shelf.Compact = compact;
                    shelf.PerformLayout();
                    shelf.ShowEntries(data, "", _ => "Prueba", _ => false, false);
                    shelf.artwork.Stop();
                    if (shelf.Cards.Count() == 0 || shelf.Cards.Count() > 40 || shelf.Entries.Count != data.Length)
                        throw new InvalidOperationException("La galería perdió fichas o creó demasiadas tarjetas.");
                    if (shelf.Cards.Any(card => card.Right > shelf.viewport.ClientSize.Width))
                        throw new InvalidOperationException("Una tarjeta desborda el ancho de la biblioteca.");
                    int count = shelf.Cards.Count();
                    shelf.GoTo(data.Length - 1);
                    shelf.artwork.Stop();
                    if (!shelf.Cards.Any(card => card.Game == data[data.Length - 1]))
                        throw new InvalidOperationException("La última ficha no es alcanzable.");
                    if (shelf.viewport.Controls.Count > 42)
                        throw new InvalidOperationException("La galería acumuló controles al desplazarse.");
                    measurements.Add(dpi + "/" + (compact ? "lista" : "portadas") + "=" + count);
                }
            }
            shelf.layoutDpi = 96;
            shelf.Compact = false;
            shelf.ShowEntries(data.Take(100).ToArray(), "", _ => "Prueba", _ => false, false, entry => entry.id.EndsWith("7", StringComparison.Ordinal) ? "B" : "A");
            shelf.ShowEntries(data.Take(23).ToArray(), "", _ => "Prueba", _ => false, false, entry => Array.IndexOf(data, entry) < 10 ? "Primera" : "Segunda");
            shelf.artwork.Stop();
            Poster nine = shelf.Cards.First(card => card.Game == data[9]);
            shelf.SetSelected(data[9]);
            shelf.Selected += shelf.SetSelected;
            shelf.MoveSelection(1, 0);
            if (shelf.current != data[9] || shelf.headings.Count == 0)
                throw new InvalidOperationException("Una sección de la galería no termina su fila.");
            shelf.MoveSelection(0, 1);
            Poster next = shelf.Cards.FirstOrDefault(card => card.Game == shelf.current);
            shelf.Selected -= shelf.SetSelected;
            if (Array.IndexOf(data, shelf.current) < 10 || next == null || nine.IsDisposed)
                throw new InvalidOperationException("La galería no pasa de una sección a la siguiente.");
            shelf.GoTo(22);
            shelf.artwork.Stop();
            if (!shelf.Cards.Any(card => card.Game == data[22]))
                throw new InvalidOperationException("La última ficha de una sección no es alcanzable.");
            shelf.SetSelected(null);
            var timings = new List<string>();
            foreach (int total in new[] { 2000, 5000, 10000 })
            {
                var corpus = data.Take(total).Select(entry => (entry, text: Searchable(entry.title + " " + entry.system))).ToArray();
                var filterTimes = new List<double>();
                var scrollTimes = new List<double>();
                long peak = 0;
                using Process process = Process.GetCurrentProcess();
                shelf.layoutDpi = 96;
                shelf.Compact = false;
                shelf.Selected += shelf.SetSelected;
                for (int attempt = 0; attempt < 28; attempt++)
                {
                    string token = (attempt % 9 + 1).ToString(CultureInfo.InvariantCulture);
                    var search = Stopwatch.StartNew();
                    Entry[] filtered = corpus.Where(item => item.text.Contains("juego") && item.text.Contains(token))
                        .Select(item => item.entry).ToArray();
                    if (filtered.Length == 0)
                        throw new InvalidOperationException("La búsqueda sintética quedó vacía.");
                    shelf.ShowEntries(filtered, "", _ => "Prueba", _ => false, false);
                    shelf.artwork.Stop();
                    search.Stop();
                    var scrollTime = Stopwatch.StartNew();
                    shelf.GoTo(filtered.Length - 1);
                    shelf.artwork.Stop();
                    scrollTime.Stop();
                    if (attempt < 4) continue;
                    filterTimes.Add(search.Elapsed.TotalMilliseconds);
                    scrollTimes.Add(scrollTime.Elapsed.TotalMilliseconds);
                    process.Refresh();
                    peak = Math.Max(peak, process.PrivateMemorySize64);
                }
                shelf.Selected -= shelf.SetSelected;
                double P95(List<double> values) => values.OrderBy(x => x).ElementAt((int)Math.Ceiling(values.Count * .95) - 1);
                if (total == 10000 && (P95(filterTimes) > 150 || P95(scrollTimes) > 150 ||
                    peak > 256L * 1024 * 1024 || shelf.viewport.Controls.Count > 42))
                    throw new InvalidOperationException("La prueba de 10.000 fichas excedió el presupuesto de 150 ms, 256 MiB o 42 controles.");
                timings.Add(String.Format(CultureInfo.InvariantCulture,
                    "{0} fichas: p95 filtro + vista={1:F2} ms, p95 ir a última ficha={2:F2} ms, proceso privado máx.={3:F1} MiB",
                    total, P95(filterTimes), P95(scrollTimes), peak / 1048576d));
            }
            return "10.000 fichas en un área de 960×550 px; tarjetas activas por DPI y vista: " +
                string.Join(", ", measurements) + ". " + string.Join(" | ", timings) + ".";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                loadingCancellation?.Cancel();
                artwork.Dispose();
                foreach (Poster card in visible.Values) card.ReleaseArtwork();
            }
            base.Dispose(disposing);
        }
    }
}
