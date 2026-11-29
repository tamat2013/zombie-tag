// A page that is taller than the screen. The menu is drawn into a texture, which gets no wheel or drag events, so the
// menu moves it itself: right stick or mouse wheel, and by itself to keep the stick selection in view.
using System;
using UnityEngine;
using UnityEngine.UIElements;
using static ZombieTag.UI.Kit;

namespace ZombieTag.UI
{
    public sealed class Scroller
    {
        /** The window and the page inside it. */
        public readonly VisualElement View, Content;

        readonly Action<float> remember;
        float offset;

        public Scroller(VisualElement parent, float start, Action<float> remember)
        {
            this.remember = remember;
            View = Box(parent);
            View.Flex();
            View.style.overflow = Overflow.Hidden;
            View.userData = this;
            Content = Box(View);
            Content.style.minHeight = Length.Percent(100);
            offset = start;
            Content.style.translate = new Translate(0, -offset);
        }

        public float Offset => offset;

        public void By(float distance)
        {
            var max = Content.layout.height - View.layout.height;
            if (float.IsNaN(max)) return;
            var next = Mathf.Clamp(offset + distance, 0, Mathf.Max(0, max));
            if (Mathf.Approximately(next, offset)) return;
            offset = next;
            Content.style.translate = new Translate(0, -offset);
            remember(offset);
        }

        /** Scrolls until the element is on screen; near the top it goes all the way up, so the header shows too. */
        public void Reveal(VisualElement element)
        {
            var e = element.worldBound;
            var view = View.worldBound;
            if (float.IsNaN(e.y) || float.IsNaN(view.y)) return;
            if (e.yMin - view.yMin + offset < view.height * 0.5f) By(-offset);
            else if (e.yMin < view.yMin + 12) By(e.yMin - view.yMin - 40);
            else if (e.yMax > view.yMax - 12) By(e.yMax - view.yMax + 40);
        }

        /** The scrolling page an element is on, or null. */
        public static Scroller Of(VisualElement element)
        {
            for (var p = element?.parent; p != null; p = p.parent)
                if (p.userData is Scroller scroller) return scroller;
            return null;
        }
    }
}
