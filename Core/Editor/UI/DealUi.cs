using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.EditorTools.UI
{
    /// <summary>The six meaning colours every theme sets.</summary>
    public enum DealMeaning
    {
        Flow,
        Value,
        Card,
        Status,
        Problem,
        Paid,
    }

    /// <summary>How much a button asks for attention.</summary>
    public enum DealButtonWeight
    {
        Primary,
        Secondary,
        Quiet,
    }

    /// <summary>What a tag marks.</summary>
    public enum DealTagKind
    {
        Neutral,
        Open,
        Paid,
        Flow,
        Value,
        Card,
        Status,
        Problem,
    }

    /// <summary>Tone of a notice row.</summary>
    public enum DealNoticeKind
    {
        Neutral,
        Ok,
        Problem,
    }

    /// <summary>Tone of a line of text.</summary>
    public enum DealTextStyle
    {
        Body,
        Title,
        Secondary,
        Label,
    }

    /// <summary>
    /// Shared components of DEAL's editor tools. Each call returns a plain <see cref="VisualElement"/> with
    /// USS classes from <c>DealComponents.uss</c>; the look comes from the theme on an attached root
    /// (<see cref="DealThemes.Attach"/>). Every text is passed in by the caller.
    /// </summary>
    public static class DealUi
    {
        // ── layout ──

        /// <summary>A scroll page; add content to the returned view (it goes to its content container).</summary>
        public static ScrollView Page()
        {
            var page = new ScrollView(ScrollViewMode.Vertical);
            page.AddToClassList("deal-page");
            page.contentContainer.AddToClassList("deal-page__content");
            return page;
        }

        /// <summary>A strip across the top of a window for pickers and actions.</summary>
        public static VisualElement Bar(params VisualElement[] children) => With(Element("deal-bar"), children);

        /// <summary>A row that wraps when the window is narrow, with even gaps between its children.</summary>
        public static VisualElement Row(params VisualElement[] children) => With(Element("deal-row"), children);

        /// <summary>A column with even gaps between its children.</summary>
        public static VisualElement Stack(params VisualElement[] children) => With(Element("deal-stack"), children);

        /// <summary>Takes the free space in a row, pushing what follows to the far end.</summary>
        public static VisualElement Spacer() => Element("deal-spacer");

        // ── text ──

        /// <summary>A line of text that wraps. Label style is set in capitals.</summary>
        public static Label Text(string text, DealTextStyle style = DealTextStyle.Body)
        {
            var label = new Label(style == DealTextStyle.Label ? Upper(text) : text);
            label.AddToClassList("deal-text");
            switch (style)
            {
                case DealTextStyle.Title: label.AddToClassList("deal-text--title"); break;
                case DealTextStyle.Secondary: label.AddToClassList("deal-text--secondary"); break;
                case DealTextStyle.Label: label.AddToClassList("deal-text--label"); break;
            }
            return label;
        }

        /// <summary>A small capitalised heading followed by a thin line to the right edge.</summary>
        public static VisualElement SectionLabel(string text)
        {
            var section = Element("deal-section");
            section.Add(Classed(new Label(Upper(text)), "deal-section__text"));
            section.Add(Element("deal-section__line"));
            return section;
        }

        // ── controls ──

        /// <summary>A button in one of three weights. Disable it with <c>SetEnabled(false)</c>.</summary>
        public static Button Button(string text, Action onClick, DealButtonWeight weight = DealButtonWeight.Secondary)
        {
            var button = new Button(onClick) { text = text };
            button.RemoveFromClassList(UnityEngine.UIElements.Button.ussClassName);
            button.AddToClassList("deal-button");
            button.AddToClassList("deal-button--" + weight.ToString().ToLowerInvariant());
            return button;
        }

        /// <summary>
        /// One choice out of a few, shown side by side (theme or language pickers). <paramref name="caption"/>
        /// may be null. <paramref name="onPick"/> gets the index; the caller rebuilds or calls
        /// <see cref="SelectSegment"/> to move the mark.
        /// </summary>
        public static VisualElement Segmented(string caption, IReadOnlyList<string> options, int selected, Action<int> onPick)
        {
            var root = Element("deal-segmented");
            if (!string.IsNullOrEmpty(caption)) root.Add(Classed(Text(caption, DealTextStyle.Label), "deal-segmented__caption"));
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var option = new Button(() => onPick?.Invoke(index)) { text = options[i] };
                option.RemoveFromClassList(UnityEngine.UIElements.Button.ussClassName);
                option.AddToClassList("deal-segmented__option");
                if (i == 0) option.AddToClassList("deal-segmented__option--first");
                if (i == options.Count - 1) option.AddToClassList("deal-segmented__option--last");
                option.EnableInClassList("deal-segmented__option--selected", i == selected);
                root.Add(option);
            }
            return root;
        }

        /// <summary>Moves the selected mark of a <see cref="Segmented"/> choice.</summary>
        public static void SelectSegment(VisualElement segmented, int selected)
        {
            int i = 0;
            segmented.Query<Button>(className: "deal-segmented__option").ForEach(option =>
                option.EnableInClassList("deal-segmented__option--selected", i++ == selected));
        }

        // ── marks ──

        /// <summary>A small label: open, paid, neutral, or one of the meaning colours.</summary>
        public static VisualElement Tag(string text, DealTagKind kind = DealTagKind.Neutral)
        {
            var tag = Element("deal-tag", "deal-tag--" + kind.ToString().ToLowerInvariant());
            if (kind == DealTagKind.Paid) tag.Add(Classed(new DealMark(DealMarkShape.Lock), "deal-tag__mark"));
            else if (kind != DealTagKind.Neutral) tag.Add(Element("deal-tag__dot"));
            tag.Add(Classed(new Label(Upper(text)), "deal-tag__text"));
            return tag;
        }

        /// <summary>A surface with a thin line round it and an optional small capitalised label on top.</summary>
        public static VisualElement Card(string label = null, params VisualElement[] content)
        {
            var card = Element("deal-card");
            if (!string.IsNullOrEmpty(label)) card.Add(Classed(new Label(Upper(label)), "deal-card__label"));
            return With(card, content);
        }

        /// <summary>
        /// A paid feature seen from the open edition: a dimmed row with a drawn lock and one line saying what
        /// the paid edition adds.
        /// </summary>
        public static VisualElement LockedRow(string title, string whatPaidAdds)
        {
            var row = Element("deal-locked");
            row.Add(Classed(new DealMark(DealMarkShape.Lock), "deal-locked__mark"));
            var body = Element("deal-locked__body");
            body.Add(Classed(new Label(title), "deal-locked__title"));
            if (!string.IsNullOrEmpty(whatPaidAdds)) body.Add(Classed(new Label(whatPaidAdds), "deal-locked__adds"));
            row.Add(body);
            return row;
        }

        /// <summary>A number on a solid plate in a meaning colour, with a small label above it (ATK on Value, MULT on Flow).</summary>
        public static VisualElement ValueReadout(string label, string value, DealMeaning meaning)
        {
            var plate = Element("deal-readout", "deal-readout--" + meaning.ToString().ToLowerInvariant());
            if (!string.IsNullOrEmpty(label)) plate.Add(Classed(new Label(Upper(label)), "deal-readout__label"));
            plate.Add(Classed(new Label(value), "deal-readout__number"));
            return plate;
        }

        /// <summary>A row that tells the user something: neutral, all good, or a problem.</summary>
        public static VisualElement Notice(string text, DealNoticeKind kind = DealNoticeKind.Neutral)
        {
            var notice = Element("deal-notice", "deal-notice--" + kind.ToString().ToLowerInvariant());
            notice.Add(Element("deal-notice__bar"));
            var shape = kind == DealNoticeKind.Ok ? DealMarkShape.Check
                : kind == DealNoticeKind.Problem ? DealMarkShape.Alert
                : DealMarkShape.Info;
            notice.Add(Classed(new DealMark(shape), "deal-notice__mark"));
            notice.Add(Classed(new Label(text), "deal-notice__text"));
            return notice;
        }

        // ── table pieces: chips, tiles, badges, list rows ──

        /// <summary>Blocks side by side that wrap to the next line when the window is narrow (one block per group of a table).</summary>
        public static VisualElement Tiles(params VisualElement[] children) => With(Element("deal-tiles"), children);

        /// <summary>A line of small chips that wraps.</summary>
        public static VisualElement Chips(params VisualElement[] children) => With(Element("deal-chips"), children);

        /// <summary>
        /// A card as a small chip: its rank and suit ("10♥"), "?" for a card whose data cannot be seen, or a
        /// short name. <paramref name="changed"/> marks a card that just arrived where it is.
        /// </summary>
        public static Label CardChip(string text, DealCardColour colour, bool changed = false)
        {
            var chip = Classed(new Label(text), "deal-chip");
            chip.AddToClassList("deal-chip--card");
            chip.AddToClassList("deal-chip--" + colour.ToString().ToLowerInvariant());
            chip.EnableInClassList("deal-chip--changed", changed);
            return chip;
        }

        /// <summary>
        /// A stored value as "name number". When <paramref name="changed"/>, the chip is marked and shows
        /// <paramref name="before"/> (if any) crossed over to the new value.
        /// </summary>
        public static VisualElement ValueChip(string name, string value, bool changed = false, string before = null)
        {
            var chip = Element("deal-chip", "deal-chip--value");
            chip.EnableInClassList("deal-chip--changed", changed);
            chip.Add(Classed(new Label(name), "deal-chip__name"));
            if (changed && !string.IsNullOrEmpty(before))
            {
                chip.Add(Classed(new Label(before), "deal-chip__before"));
                chip.Add(Classed(new Label("→"), "deal-chip__arrow"));
            }
            chip.Add(Classed(new Label(string.IsNullOrEmpty(value) ? "—" : value), "deal-chip__value"));
            return chip;
        }

        /// <summary>A quiet chip that does something when clicked ("+39", "show less").</summary>
        public static Button MoreChip(string text, Action onClick)
        {
            var button = new Button(onClick) { text = text };
            button.RemoveFromClassList(UnityEngine.UIElements.Button.ussClassName);
            button.AddToClassList("deal-chip");
            button.AddToClassList("deal-chip--more");
            return button;
        }

        /// <summary>A small solid plate in a meaning colour, for a mode the user must not miss ("LIVE").</summary>
        public static VisualElement Badge(string text, DealMeaning meaning)
        {
            var badge = Element("deal-badge", "deal-badge--" + meaning.ToString().ToLowerInvariant());
            badge.Add(Classed(new Label(Upper(text)), "deal-badge__text"));
            return badge;
        }

        /// <summary>Marks a <see cref="Card"/> as the one that matters now (whose turn it is).</summary>
        public static void MarkCard(VisualElement card, bool marked) => card?.EnableInClassList("deal-card--marked", marked);

        /// <summary>
        /// A switch shown as a chip with a dot in a meaning colour (kind filters). <paramref name="onChange"/>
        /// gets the new state; the chip updates itself.
        /// </summary>
        public static Button FilterChip(string text, DealTagKind kind, bool on, Action<bool> onChange)
        {
            Button button = null;
            button = new Button(() =>
            {
                bool now = !button.ClassListContains("deal-filter--on");
                button.EnableInClassList("deal-filter--on", now);
                onChange?.Invoke(now);
            });
            button.RemoveFromClassList(UnityEngine.UIElements.Button.ussClassName);
            button.AddToClassList("deal-filter");
            button.EnableInClassList("deal-filter--on", on);
            button.Add(Element("deal-dot", "deal-dot--" + kind.ToString().ToLowerInvariant()));
            button.Add(Classed(new Label(text), "deal-filter__text"));
            return button;
        }

        /// <summary>A row of a list that can be chosen. Mark the chosen one with <see cref="SelectListRow"/>.</summary>
        public static VisualElement ListRow(Action onClick, params VisualElement[] children)
        {
            var row = Element("deal-list-row");
            if (onClick != null)
                row.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    onClick();
                    e.StopPropagation();
                });
            return With(row, children);
        }

        /// <summary>Marks or unmarks a <see cref="ListRow"/> as the chosen one.</summary>
        public static void SelectListRow(VisualElement row, bool selected) => row?.EnableInClassList("deal-list-row--selected", selected);

        /// <summary>A short fixed-width number at the start of a list row.</summary>
        public static Label ListNumber(string text) => Classed(new Label(text), "deal-list-row__number");

        // ── helpers ──

        private static VisualElement Element(params string[] classes)
        {
            var element = new VisualElement();
            foreach (var c in classes) element.AddToClassList(c);
            return element;
        }

        private static T Classed<T>(T element, string className) where T : VisualElement
        {
            element.AddToClassList(className);
            return element;
        }

        private static VisualElement With(VisualElement parent, VisualElement[] children)
        {
            if (children == null) return parent;
            foreach (var child in children)
            {
                if (child != null) parent.Add(child);
            }
            return parent;
        }

        // USS has no text-transform; small labels are capitalised here. Chinese text is unchanged.
        private static string Upper(string text) => text?.ToUpperInvariant();
    }

    /// <summary>The colour a card chip is drawn in.</summary>
    public enum DealCardColour
    {
        /// <summary>Spades and clubs.</summary>
        Black,
        /// <summary>Hearts and diamonds.</summary>
        Red,
        /// <summary>A card whose data this device may not see.</summary>
        Unknown,
        /// <summary>A card without a suit, shown by name.</summary>
        Plain,
    }

    /// <summary>
    /// A thin strip with one mark per position (an event number), a playhead and an optional window box.
    /// Marks take the element's own resolved <c>color</c>, so a meaning class (<c>deal-track--flow</c>…)
    /// decides it. Where more positions fall on one pixel than can be told apart, each pixel column shows
    /// one mark whose strength follows how many fall there.
    /// </summary>
    public class DealTrack : VisualElement
    {
        private int[] _marks = Array.Empty<int>();
        private int _from = 1, _to = 1;
        private int _playhead = -1;
        private int _windowFrom = -1, _windowTo = -1;
        private readonly VisualElement _head;
        private readonly VisualElement _window;

        public DealTrack(DealTagKind kind = DealTagKind.Neutral)
        {
            AddToClassList("deal-track");
            AddToClassList("deal-track--" + kind.ToString().ToLowerInvariant());
            _window = new VisualElement { pickingMode = PickingMode.Ignore };
            _window.AddToClassList("deal-track__window");
            Add(_window);
            _head = new VisualElement { pickingMode = PickingMode.Ignore };
            _head.AddToClassList("deal-track__playhead");
            Add(_head);
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => Place());
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        /// <summary>First and last position the strip shows.</summary>
        public int From => _from;
        public int To => _to;

        /// <summary>The positions to mark, sorted from low to high.</summary>
        public void SetMarks(int[] sorted)
        {
            _marks = sorted ?? Array.Empty<int>();
            MarkDirtyRepaint();
        }

        /// <summary>Which positions the strip spans.</summary>
        public void SetRange(int from, int to)
        {
            _from = from;
            _to = Math.Max(from, to);
            Place();
            MarkDirtyRepaint();
        }

        /// <summary>Where the playhead stands; -1 hides it.</summary>
        public void SetPlayhead(int position)
        {
            _playhead = position;
            Place();
        }

        /// <summary>A box around a span of positions (the part another strip zooms into); -1 hides it.</summary>
        public void SetWindow(int from, int to)
        {
            _windowFrom = from;
            _windowTo = to;
            Place();
        }

        /// <summary>The position under a point given in this element's own coordinates.</summary>
        public int PositionAt(float localX)
        {
            float w = contentRect.width;
            if (w <= 0f || _to <= _from) return _from;
            float t = Mathf.Clamp01(localX / w);
            return Mathf.Clamp(Mathf.RoundToInt(_from + t * (_to - _from)), _from, _to);
        }

        private float X(float position)
        {
            float w = contentRect.width;
            if (_to <= _from) return 0f;
            return (position - _from) / (_to - _from) * w;
        }

        private void Place()
        {
            bool head = _playhead >= _from && _playhead <= _to;
            _head.style.display = head ? DisplayStyle.Flex : DisplayStyle.None;
            if (head) _head.style.left = X(_playhead) - 1f;
            bool box = _windowFrom >= 0 && _windowTo >= _windowFrom;
            _window.style.display = box ? DisplayStyle.Flex : DisplayStyle.None;
            if (box)
            {
                float a = X(Mathf.Max(_windowFrom, _from)), b = X(Mathf.Min(_windowTo, _to));
                _window.style.left = a;
                _window.style.width = Mathf.Max(3f, b - a);
            }
        }

        private static int LowerBound(int[] a, int value)
        {
            int lo = 0, hi = a.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (a[mid] < value) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        // Marks are plain rectangles written straight into one mesh: a long recording puts a mark in every
        // pixel column, and drawing those as vector paths costs far more than the editor can spare while a
        // game runs.
        private static readonly List<(float x, float w, float y, float h, float a)> Quads = new List<(float, float, float, float, float)>();

        private void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (rect.width <= 1f || rect.height <= 1f || _marks.Length == 0) return;
            var color = resolvedStyle.color;
            int first = LowerBound(_marks, _from), last = LowerBound(_marks, _to + 1);
            if (last <= first) return;
            int span = _to - _from + 1;
            int columns = Mathf.Max(1, Mathf.FloorToInt(rect.width));
            float h = rect.height;
            Quads.Clear();

            if (span <= columns / 3)
            {
                // few enough positions: one clear tick each
                float tick = Mathf.Clamp(rect.width / span * 0.5f, 2f, 6f);
                for (int i = first; i < last; i++) Quads.Add((X(_marks[i]) - tick * 0.5f, tick, 1f, h - 2f, 1f));
            }
            else
            {
                // dense: one mark per pixel column, its strength by how many positions fall in it
                var counts = new int[columns];
                int max = 1;
                for (int i = first; i < last; i++)
                {
                    int c = Mathf.Clamp(Mathf.FloorToInt((_marks[i] - _from) / (float)span * columns), 0, columns - 1);
                    if (++counts[c] > max) max = counts[c];
                }
                float logMax = Mathf.Log(1 + max);
                for (int c = 0; c < columns; c++)
                {
                    if (counts[c] == 0) continue;
                    float strength = max <= 1 ? 1f : 0.35f + 0.65f * Mathf.Log(1 + counts[c]) / logMax;
                    float bar = Mathf.Lerp(h * 0.45f, h - 2f, strength);
                    Quads.Add((c, 1f, (h - bar) * 0.5f, bar, strength));
                }
            }
            if (Quads.Count == 0) return;
            int n = Mathf.Min(Quads.Count, 16000);
            var mesh = context.Allocate(n * 4, n * 6);
            for (int i = 0; i < n; i++)
            {
                var (x, w, y, qh, a) = Quads[i];
                var tint = new Color(color.r, color.g, color.b, color.a * a);
                mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(x + w, y, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(x + w, y + qh, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(x, y + qh, Vertex.nearZ), tint = tint });
                ushort b = (ushort)(i * 4);
                mesh.SetNextIndex(b);
                mesh.SetNextIndex((ushort)(b + 1));
                mesh.SetNextIndex((ushort)(b + 2));
                mesh.SetNextIndex(b);
                mesh.SetNextIndex((ushort)(b + 2));
                mesh.SetNextIndex((ushort)(b + 3));
            }
        }
    }

    /// <summary>Shapes a <see cref="DealMark"/> can draw.</summary>
    public enum DealMarkShape
    {
        Lock,
        Check,
        Alert,
        Info,
    }

    /// <summary>
    /// A small drawn mark (lock, check, alert, info) in its own resolved <c>color</c>, so the theme decides
    /// its colour. Drawn with vector paths rather than a font glyph or an image.
    /// </summary>
    public class DealMark : VisualElement
    {
        public DealMarkShape Shape { get; }

        public DealMark(DealMarkShape shape)
        {
            Shape = shape;
            AddToClassList("deal-mark");
            AddToClassList("deal-mark--" + shape.ToString().ToLowerInvariant());
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        private void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            float s = Mathf.Min(rect.width, rect.height) / 12f;
            var o = new Vector2(rect.x + (rect.width - 12f * s) * 0.5f, rect.y + (rect.height - 12f * s) * 0.5f);
            Vector2 P(float x, float y) => o + new Vector2(x * s, y * s);

            var painter = context.painter2D;
            var color = resolvedStyle.color;
            painter.strokeColor = color;
            painter.fillColor = color;
            painter.lineWidth = 1.5f * s;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;

            switch (Shape)
            {
                case DealMarkShape.Lock:
                    painter.BeginPath();
                    painter.MoveTo(P(3.6f, 6.2f));
                    painter.LineTo(P(3.6f, 4.2f));
                    painter.Arc(P(6f, 4.2f), 2.4f * s, Angle.Degrees(180f), Angle.Degrees(360f));
                    painter.LineTo(P(8.4f, 6.2f));
                    painter.Stroke();
                    painter.BeginPath();
                    painter.MoveTo(P(2f, 5.8f));
                    painter.LineTo(P(10f, 5.8f));
                    painter.LineTo(P(10f, 11.2f));
                    painter.LineTo(P(2f, 11.2f));
                    painter.ClosePath();
                    painter.Fill();
                    break;

                case DealMarkShape.Check:
                    painter.lineWidth = 1.8f * s;
                    painter.BeginPath();
                    painter.MoveTo(P(2.2f, 6.4f));
                    painter.LineTo(P(4.9f, 9.1f));
                    painter.LineTo(P(9.8f, 3.2f));
                    painter.Stroke();
                    break;

                case DealMarkShape.Alert:
                    painter.lineWidth = 1.3f * s;
                    painter.BeginPath();
                    painter.MoveTo(P(6f, 1.2f));
                    painter.LineTo(P(11.2f, 10.6f));
                    painter.LineTo(P(0.8f, 10.6f));
                    painter.ClosePath();
                    painter.Stroke();
                    painter.lineWidth = 1.5f * s;
                    painter.BeginPath();
                    painter.MoveTo(P(6f, 4.6f));
                    painter.LineTo(P(6f, 7.2f));
                    painter.Stroke();
                    painter.BeginPath();
                    painter.Arc(P(6f, 9.1f), 0.8f * s, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.Fill();
                    break;

                case DealMarkShape.Info:
                    painter.lineWidth = 1.3f * s;
                    painter.BeginPath();
                    painter.Arc(P(6f, 6f), 5f * s, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.ClosePath();
                    painter.Stroke();
                    painter.lineWidth = 1.5f * s;
                    painter.BeginPath();
                    painter.MoveTo(P(6f, 5.4f));
                    painter.LineTo(P(6f, 8.6f));
                    painter.Stroke();
                    painter.BeginPath();
                    painter.Arc(P(6f, 3.5f), 0.8f * s, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.Fill();
                    break;
            }
        }
    }
}
