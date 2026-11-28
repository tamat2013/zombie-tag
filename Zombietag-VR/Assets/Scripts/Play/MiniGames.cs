// The VR task games, done with the hands on a panel in front of the console. VR only: the regular game has its own.
// Pure logic: a hand (or the mouse) is a point on the panel that is pressed or not, and a game describes what to draw.
// Units are meters on the panel, x right, y up, the middle is (0, 0); the panel is 0.6 x 0.4.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ZombieTag.Play
{
    public struct Part
    {
        public bool Round;
        public Vector2 Pos, Size;
        /** Degrees, counter-clockwise. */
        public float Angle;
        /** How far it stands out of the panel toward the player. */
        public float Height;
        public Color Color;
    }

    public abstract class MiniGame
    {
        protected static readonly Color Metal = new Color(0.32f, 0.35f, 0.38f), Dark = new Color(0.1f, 0.11f, 0.13f),
            Red = new Color(0.9f, 0.22f, 0.2f), Green = new Color(0.25f, 0.85f, 0.4f), Yellow = new Color(0.98f, 0.8f, 0.1f),
            Blue = new Color(0.22f, 0.5f, 0.95f), White = new Color(0.92f, 0.92f, 0.9f);

        bool wasDown = true; // the press that opened the panel does not grab anything

        /** 0..1; the task is done at 1. */
        public float Progress { get; protected set; }
        /** Something is in the hand right now. */
        public bool Held { get; protected set; }
        /** A reading shown on the panel (numbers only, so nothing needs translating). */
        public string Label { get; protected set; } = "";
        public bool Done => Progress >= 1;

        public void Tick(bool down, Vector2 hand, float dt)
        {
            var grabbed = down && !wasDown;
            wasDown = down;
            if (!Done) Step(down, grabbed, hand, dt);
        }

        protected abstract void Step(bool down, bool grabbed, Vector2 hand, float dt);
        public abstract void Draw(List<Part> parts);

        protected static void Box(List<Part> parts, Vector2 pos, float w, float h, Color color, float height = 0.012f, float angle = 0) =>
            parts.Add(new Part { Pos = pos, Size = new Vector2(w, h), Color = color, Height = height, Angle = angle });

        protected static void Disc(List<Part> parts, Vector2 pos, float diameter, Color color, float height = 0.012f) =>
            parts.Add(new Part { Round = true, Pos = pos, Size = new Vector2(diameter, diameter), Color = color, Height = height });

        protected static void Line(List<Part> parts, Vector2 from, Vector2 to, float width, Color color, float height)
        {
            var d = to - from;
            Box(parts, (from + to) / 2, d.magnitude, width, color, height, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        protected static float AngleOf(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;

        /** `speed` is the task-speed multiplier from upgrades (1 = base). */
        public static MiniGame Create(string type, float speed, int seed)
        {
            switch (type)
            {
                case "wires": return new WiresGame(seed);
                case "machine": return new CrankGame(speed);
                case "download": return new DriveGame(speed);
                case "trash": return new TrashGame(speed);
                case "temperature": return new DialGame(speed, seed);
                default: throw new ArgumentException("Unknown task " + type);
            }
        }
    }

    /** Drag each cable end into the socket of its color. */
    public sealed class WiresGame : MiniGame
    {
        static readonly Color[] Colors = { Red, Blue, Yellow, Green };
        readonly int[] socketOf = { 0, 1, 2, 3 }; // row of the socket that matches each cable
        readonly bool[] linked = new bool[4];
        int held = -1;
        Vector2 end;

        public WiresGame(int seed)
        {
            var random = new System.Random(seed);
            do socketOf = socketOf.OrderBy(_ => random.Next()).ToArray();
            while (socketOf.SequenceEqual(new[] { 0, 1, 2, 3 }));
        }

        static float Row(int i) => 0.09f - i * 0.075f;
        public Vector2 Plug(int cable) => new Vector2(-0.2f, Row(cable));
        public Vector2 Socket(int cable) => new Vector2(0.2f, Row(socketOf[cable]));

        protected override void Step(bool down, bool grabbed, Vector2 hand, float dt)
        {
            if (grabbed)
                for (int i = 0; i < 4; i++)
                    if (!linked[i] && Vector2.Distance(hand, Plug(i)) < 0.05f) { held = i; end = hand; }
            if (held >= 0 && down) end = hand;
            else if (held >= 0)
            {
                if (Vector2.Distance(end, Socket(held)) < 0.05f) linked[held] = true;
                held = -1;
            }
            Held = held >= 0;
            Progress = linked.Count(l => l) / 4f;
        }

        public override void Draw(List<Part> parts)
        {
            for (int i = 0; i < 4; i++)
            {
                Disc(parts, Socket(i), 0.058f, Colors[i], 0.01f);
                Disc(parts, Socket(i), 0.032f, Dark, 0.014f);
                var tip = linked[i] ? Socket(i) : held == i ? end : Plug(i) + new Vector2(0.05f, 0);
                Line(parts, Plug(i) - new Vector2(0.07f, 0), tip, 0.018f, Colors[i], 0.018f + (held == i ? 0.012f : 0));
                Box(parts, Plug(i) - new Vector2(0.075f, 0), 0.035f, 0.045f, Metal, 0.03f);
                Disc(parts, linked[i] || held == i ? tip : Plug(i), 0.038f, Colors[i], 0.035f);
            }
        }
    }

    /** Turn the hand wheel of the machine clockwise, a few full turns. */
    public sealed class CrankGame : MiniGame
    {
        public static readonly Vector2 Center = new Vector2(0, -0.03f);
        public const float Radius = 0.11f;
        readonly float needed;
        float angle = 90, turned;

        public CrankGame(float speed) => needed = 360 * 3 / Mathf.Max(0.1f, speed);

        public Vector2 Handle => Center + Radius * new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

        protected override void Step(bool down, bool grabbed, Vector2 hand, float dt)
        {
            if (grabbed && Vector2.Distance(hand, Handle) < 0.06f) Held = true;
            if (!down) Held = false;
            if (Held)
            {
                var next = AngleOf(hand - Center);
                var delta = Mathf.DeltaAngle(angle, next);
                // Clockwise counts, turning back takes it away again.
                if (Mathf.Abs(delta) < 100) turned = Mathf.Max(0, turned - delta);
                angle = next;
            }
            Progress = Mathf.Clamp01(turned / needed + 0.0001f * (turned >= needed ? 1 : 0));
            Label = $"{Mathf.FloorToInt(Progress * 100)}%";
        }

        public override void Draw(List<Part> parts)
        {
            for (int i = 0; i < 24; i++) // the rim; the lit part shows how far it got
            {
                var a = (90 - i * 15) * Mathf.Deg2Rad;
                Box(parts, Center + Radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 0.03f, 0.016f,
                    i < Progress * 24 ? Green : Metal, 0.016f, 90 - i * 15 + 90);
            }
            for (int i = 0; i < 3; i++) Line(parts, Center, Center + (Quaternion.Euler(0, 0, i * 120) * (Handle - Center)).XY(), 0.014f, Metal, 0.012f);
            Disc(parts, Center, 0.05f, Dark, 0.024f);
            Disc(parts, Handle, 0.052f, Held ? Yellow : Red, 0.05f);
            // Arrow: which way to turn.
            Line(parts, new Vector2(0.14f, 0.07f), new Vector2(0.17f, 0.0f), 0.012f, Yellow, 0.008f);
            Line(parts, new Vector2(0.17f, 0.0f), new Vector2(0.145f, 0.02f), 0.012f, Yellow, 0.008f);
            Line(parts, new Vector2(0.17f, 0.0f), new Vector2(0.185f, 0.032f), 0.012f, Yellow, 0.008f);
        }
    }

    /** Push the USB drive into the port and keep holding it there while the files copy. */
    public sealed class DriveGame : MiniGame
    {
        public static readonly Vector2 Start = new Vector2(-0.18f, -0.08f), Port = new Vector2(0.15f, -0.08f);
        readonly float seconds;
        Vector2 drive = Start;
        bool inside;

        public DriveGame(float speed) => seconds = 6f / Mathf.Max(0.1f, speed);

        protected override void Step(bool down, bool grabbed, Vector2 hand, float dt)
        {
            if (grabbed && Vector2.Distance(hand, drive) < 0.06f) Held = true;
            if (!down) { Held = false; drive = Start; }
            if (Held) drive = Vector2.Distance(hand, Port) < 0.05f ? Port : hand;
            inside = Held && drive == Port;
            if (inside) Progress = Mathf.Clamp01(Progress + dt / seconds);
            Label = $"{Mathf.FloorToInt(Progress * 100)}%";
        }

        public override void Draw(List<Part> parts)
        {
            Box(parts, new Vector2(0, 0.055f), 0.44f, 0.04f, Dark, 0.006f);
            if (Progress > 0) Box(parts, new Vector2(-0.215f + 0.215f * Progress, 0.055f), 0.43f * Progress, 0.026f, Green, 0.012f);
            Box(parts, Port + new Vector2(0.065f, 0), 0.09f, 0.1f, Metal, 0.02f);
            Box(parts, Port + new Vector2(0.022f, 0), 0.012f, 0.05f, Dark, 0.026f);
            Disc(parts, Port + new Vector2(0.075f, 0.025f), 0.016f, inside ? Green : Red, 0.03f);
            Box(parts, drive - new Vector2(0.025f, 0), 0.08f, 0.05f, Held ? Yellow : Blue, 0.035f);
            Box(parts, drive + new Vector2(0.025f, 0), 0.03f, 0.028f, White, 0.03f);
        }
    }

    /** Pick up the trash bags and drop them into the chute. */
    public sealed class TrashGame : MiniGame
    {
        public static readonly Vector2 Chute = new Vector2(0, -0.12f);
        readonly Vector2[] home;
        readonly bool[] gone;
        int held = -1;
        Vector2 at;

        public TrashGame(float speed)
        {
            var count = Mathf.Clamp(Mathf.RoundToInt(3 / Mathf.Max(0.1f, speed)), 2, 3);
            home = new[] { new Vector2(-0.18f, 0.05f), new Vector2(0.18f, 0.05f), new Vector2(0, 0.08f) }.Take(count).ToArray();
            gone = new bool[count];
        }

        public int Bags => home.Length;
        public Vector2 Bag(int i) => home[i];

        protected override void Step(bool down, bool grabbed, Vector2 hand, float dt)
        {
            if (grabbed)
                for (int i = 0; i < home.Length; i++)
                    if (!gone[i] && Vector2.Distance(hand, home[i]) < 0.06f) { held = i; at = hand; }
            if (held >= 0 && down) at = hand;
            else if (held >= 0)
            {
                if (Mathf.Abs(at.x - Chute.x) < 0.09f && Mathf.Abs(at.y - Chute.y) < 0.07f) gone[held] = true;
                held = -1;
            }
            Held = held >= 0;
            Progress = gone.Count(g => g) / (float)gone.Length;
        }

        public override void Draw(List<Part> parts)
        {
            Box(parts, Chute, 0.18f, 0.1f, Metal, 0.012f);
            Box(parts, Chute, 0.15f, 0.07f, Dark, 0.018f);
            for (int i = 0; i < home.Length; i++)
            {
                if (gone[i]) continue;
                var p = held == i ? at : home[i];
                var lift = held == i ? 0.02f : 0;
                Disc(parts, p, 0.085f, new Color(0.17f, 0.2f, 0.17f), 0.04f + lift);
                Box(parts, p + new Vector2(0, 0.047f), 0.026f, 0.026f, new Color(0.17f, 0.2f, 0.17f), 0.035f + lift, 45);
                Box(parts, p + new Vector2(0, 0.04f), 0.04f, 0.009f, Yellow, 0.044f + lift);
            }
        }
    }

    /** Turn the dial until the thermometer reaches the mark, and keep it there. */
    public sealed class DialGame : MiniGame
    {
        public static readonly Vector2 Center = new Vector2(-0.11f, -0.04f);
        const float Max = 60;
        readonly float holdSeconds, target;
        float value, angle, onTarget;
        float last;

        public DialGame(float speed, int seed)
        {
            holdSeconds = 1.2f / Mathf.Max(0.1f, speed);
            var random = new System.Random(seed);
            target = random.Next(34, 48);
            value = random.Next(8, 20);
        }

        public float Value => value;
        public float Target => target;

        protected override void Step(bool down, bool grabbed, Vector2 hand, float dt)
        {
            if (grabbed && Vector2.Distance(hand, Center) < 0.13f) { Held = true; last = AngleOf(hand - Center); }
            if (!down) Held = false;
            if (Held)
            {
                var next = AngleOf(hand - Center);
                var delta = Mathf.DeltaAngle(last, next);
                last = next;
                if (Mathf.Abs(delta) < 100)
                {
                    angle += delta;
                    value = Mathf.Clamp(value - delta * 0.18f, 0, Max); // clockwise heats
                }
            }
            onTarget = Mathf.Abs(value - target) <= 1.5f ? onTarget + dt : 0;
            Progress = Mathf.Clamp01(onTarget / holdSeconds);
            Label = $"{Mathf.RoundToInt(value)}° → {target}°";
        }

        public override void Draw(List<Part> parts)
        {
            Disc(parts, Center, 0.17f, Metal, 0.014f);
            Disc(parts, Center, 0.13f, Held ? new Color(0.3f, 0.3f, 0.34f) : Dark, 0.03f);
            var a = (90 + angle) * Mathf.Deg2Rad;
            Line(parts, Center, Center + 0.065f * new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 0.016f, Yellow, 0.036f);

            const float bottom = -0.15f, height = 0.24f, x = 0.14f;
            Box(parts, new Vector2(x, bottom + height / 2), 0.05f, height + 0.02f, Dark, 0.006f);
            var level = height * value / Max;
            Box(parts, new Vector2(x, bottom + level / 2), 0.028f, Mathf.Max(0.002f, level), onTarget > 0 ? Green : Red, 0.012f);
            Box(parts, new Vector2(x, bottom + height * target / Max), 0.085f, 0.009f, Green, 0.018f);
        }
    }

    static class VectorExtensions
    {
        public static Vector2 XY(this Vector3 v) => new Vector2(v.x, v.y);
    }
}
