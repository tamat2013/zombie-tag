// The shared components of the regular game that the shop, skins and profile screens use (src/components/Button.tsx and
// ui.tsx): buttons, pills, tabs, section titles, grids with pages, and the hint and bar pieces.
using System;
using UnityEngine;
using UnityEngine.UIElements;
using static ZombieTag.UI.Kit;

namespace ZombieTag.UI
{
    public enum Look { Primary, Danger, Gold, Dark, Blue }

    public static class Widgets
    {
        /**
         * A chunky button standing on its own shadow. `name` is what the pointer and the stick find it by. A button without
         * `run` is shown disabled: it can still be selected (so the selection stays put) but does nothing.
         */
        public static VisualElement PushButton(VisualElement parent, string name, string title, Look look, Action run, bool small = false,
            Action<VisualElement> lead = null, Action<VisualElement> trail = null)
        {
            var round = small ? Radius("sm") : Radius("md") + 4;
            var outer = Box(parent).Fill(Black(0.38f)).Round(round).Button(name, run, run == null ? 0 : 0.7f);
            outer.style.paddingBottom = small ? 4 : 6;
            var fill = look == Look.Primary ? Toxic : look == Look.Danger ? Blood : look == Look.Gold ? Gold : look == Look.Blue ? Blue : PanelLight;
            var face = Row(outer, Align.Center).Fill(fill).Round(round).Pad(small ? 16 : 24, small ? 8 : 14);
            face.style.justifyContent = Justify.Center;
            face.style.minHeight = small ? 40 : 56;
            var color = look == Look.Dark ? Main : Ink;
            lead?.Invoke(face);
            var label = Text(face, title, small ? 13 : 18, 900, color, true, false);
            label.style.overflow = Overflow.Visible;
            trail?.Invoke(face);
            face.Gap(8);
            if (run == null) outer.style.opacity = 0.45f;
            return outer;
        }

        public static VisualElement Pill(VisualElement parent) =>
            Row(parent, Align.Center).Fill(new Color(13 / 255f, 10 / 255f, 31 / 255f, 0.55f)).Round(20).Pad(12, 6).Border(2, White(0.14f));

        public static VisualElement Tag(VisualElement parent, string text)
        {
            var tag = Box(parent).Fill(Toxic).Round(12).Pad(10, 3);
            tag.style.rotate = new Rotate(new Angle(3));
            var label = Raw(tag, T(text).ToUpperInvariant(), 11, 900, Ink, true, false);
            label.style.letterSpacing = 0.8f;
            label.style.overflow = Overflow.Visible;
            return tag;
        }

        /** The row of pill shaped tabs; chips of the shop filter look the same but are gold. */
        public static VisualElement Tabs(VisualElement parent, string prefix, string[] ids, string[] titles, string active, Action<string> pick, Color on, bool chips = false)
        {
            var row = Row(parent);
            row.style.flexWrap = Wrap.Wrap;
            for (var i = 0; i < ids.Length; i++)
            {
                var id = ids[i];
                var chosen = id == active;
                var tab = Box(row).Fill(chosen ? on : Panel).Round(chips ? 18 : 20).Pad(chips ? 14 : 16, chips ? 8 : 10).Border(2, White(0.1f)).Button(prefix + "/" + id, () => pick(id));
                var label = Text(tab, titles[i], chips ? 13 : 14, chosen && !chips ? 900 : 800, chosen ? Ink : chips ? Main : Dim, true, false);
                label.style.overflow = Overflow.Visible;
            }
            row.Gap(8);
            return row;
        }

        /** The small coloured bar with a title and how many of them are yours. */
        public static VisualElement SectionTitle(VisualElement parent, string title, Color color, string count = null)
        {
            var row = Row(parent, Align.Center).Top(4);
            Box(row).Size(6, 18).Fill(color).Round(2).Border(1.5f, White(0.12f));
            Text(row, title, 17, 900).Flex();
            if (count != null) Raw(row, count, 13, 700, Muted, false, false);
            row.Gap(8);
            return row;
        }

        public static Label Hint(VisualElement parent, string english) => Text(parent, english, 12, 400, Dim);

        public static VisualElement Bar(VisualElement parent, double value, float height, Color color)
        {
            var track = ProgressBar(parent, value, height);
            track[0].style.backgroundColor = color;
            return track;
        }

        /** An emoji of the regular game, drawn as its line icon. */
        public static Label Glyph(VisualElement parent, string emoji, float size, Color color)
        {
            var name = EmojiIcon(emoji);
            return name == null ? Raw(parent, emoji ?? "", size, 400, color, true, false) : Icon(parent, name, size, color);
        }

        /** Items that wrap onto more rows, `gap` apart both ways. Give each child the margin returned by Cell. */
        public static VisualElement WrapGrid(VisualElement parent, float gap)
        {
            var grid = Row(parent);
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.marginLeft = grid.style.marginRight = -gap / 2;
            grid.style.marginTop = -gap / 2;
            grid.style.marginBottom = -gap / 2;
            return grid;
        }

        public static VisualElement Cell(VisualElement grid, float basis, float minWidth, float gap)
        {
            var cell = Box(grid);
            cell.style.flexGrow = 1;
            cell.style.flexShrink = 1;
            cell.style.flexBasis = basis;
            cell.style.minWidth = minWidth;
            cell.style.marginLeft = cell.style.marginRight = cell.style.marginTop = cell.style.marginBottom = gap / 2;
            return cell;
        }

        /**
         * One page of a grid with fixed rows, and under it the pager (when there is more than one page) sharing its row with
         * `footer`. Takes the free height of its parent.
         */
        public static void Paged(VisualElement parent, int count, int columns, int rows, float cellHeight, float gap, int page,
            Action<int> turn, Action<VisualElement, int> build, Action<VisualElement> footer = null)
        {
            var perPage = columns * rows;
            var pages = Mathf.Max(1, (count + perPage - 1) / perPage);
            page = Mathf.Clamp(page, 0, pages - 1);

            var grid = Box(parent);
            var index = page * perPage;
            for (var r = 0; r < rows && index < count; r++)
            {
                var row = Row(grid).Size(-1, cellHeight);
                if (r > 0) row.style.marginTop = gap;
                for (var c = 0; c < columns; c++)
                {
                    var cell = Box(row);
                    cell.Flex();
                    if (index < count) build(cell, index++);
                }
                row.Gap(gap);
            }

            Box(parent).Flex();
            if (pages <= 1 && footer == null) return;
            var bottom = Row(parent, Align.FlexEnd);
            var left = Box(bottom);
            left.Flex();
            footer?.Invoke(left);
            if (pages <= 1) return;

            var pager = Row(bottom, Align.Center).Size(-1, 36);
            Arrow(pager, "Previous page", "chevron-left", page > 0 ? () => turn(page - 1) : (Action)null);
            var number = Raw(pager, $"{page + 1} / {pages}", 13, 800, Dim, true, false);
            number.style.minWidth = 48;
            number.languageDirection = LanguageDirection.LTR;
            Arrow(pager, "Next page", "chevron-right", page < pages - 1 ? () => turn(page + 1) : (Action)null);
            pager.Gap(10);
        }

        static void Arrow(VisualElement parent, string name, string icon, Action run)
        {
            var button = Box(parent).Size(34, 34).Round(17).Fill(Toxic).BorderBottom(3, ToxicDark).Center().Button(name, run, run == null ? 0 : 0.6f);
            Icon(button, icon, 22, Ink, true);
            if (run == null) button.style.opacity = 0.3f;
        }

        /** A dashed 2 px outline (UI Toolkit borders are solid only). */
        public static void Dashed(VisualElement e, Color color, float radius)
        {
            e.generateVisualContent += context =>
            {
                var p = context.painter2D;
                p.strokeColor = color;
                p.lineWidth = 2;
                var w = e.resolvedStyle.width;
                var h = e.resolvedStyle.height;
                void Line(Vector2 from, Vector2 to)
                {
                    var length = Vector2.Distance(from, to);
                    var step = (to - from) / length;
                    for (var d = 0f; d < length; d += 12)
                    {
                        p.BeginPath();
                        p.MoveTo(from + step * d);
                        p.LineTo(from + step * Mathf.Min(length, d + 7));
                        p.Stroke();
                    }
                }
                void Corner(Vector2 center, float start)
                {
                    p.BeginPath();
                    p.Arc(center, radius - 1, new Angle(start), new Angle(start + 90));
                    p.Stroke();
                }
                Line(new Vector2(radius, 1), new Vector2(w - radius, 1));
                Line(new Vector2(radius, h - 1), new Vector2(w - radius, h - 1));
                Line(new Vector2(1, radius), new Vector2(1, h - radius));
                Line(new Vector2(w - 1, radius), new Vector2(w - 1, h - radius));
                Corner(new Vector2(radius, radius), 180);
                Corner(new Vector2(w - radius, radius), 270);
                Corner(new Vector2(w - radius, h - radius), 0);
                Corner(new Vector2(radius, h - radius), 90);
            };
        }
    }
}
