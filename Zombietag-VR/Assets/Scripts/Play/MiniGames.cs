// The VR task games, done with the hands on a panel in front of the console. VR only: the regular game has its own.
// Pure logic: a hand (or the mouse) is a point on the panel that is pressed or not, and a game describes what to draw.
// Units are meters on the panel, x right, y up, the middle is (0, 0); the panel is 0.6 x 0.4.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ZombieTag.Play
{
    /** One model (made by Tools/blender_make_panels.py) on the panel. */
    public struct Part
    {
        public string Model;
        public Vector2 Pos, Scale;
        /** Degrees, counter-clockwise. */
        public float Angle;
        /** How far its back stands out of the panel toward the player. */
        public float Height;
        /** The color of its "Tint" and "Lamp" surfaces. */
        public Color? Tint;
    }

    public abstract class MiniGame
    {
        /** The floor of the case: where flat things lie. */
        public const float Floor = 0.008f;
        protected static readonly Color Dim = new Color(0.12f, 0.13f, 0.14f), Red = new Color(0.8f, 0.07f, 0.05f),
            Green = new Color(0.12f, 0.75f, 0.28f), Yellow = new Color(0.95f, 0.68f, 0.03f), Blue = new Color(0.06f, 0.28f, 0.85f);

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

        protected static void Add(List<Part> parts, string model, Vector2 pos, float height = Floor, Color? tint = null,
            float angle = 0, Vector2? scale = null) =>
            parts.Add(new Part { Model = model, Pos = pos, Height = height, Tint = tint, Angle = angle, Scale = scale ?? Vector2.one });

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
                var terminal = Plug(i) - new Vector2(0.072f, 0);
                var tip = linked[i] ? Socket(i) : held == i ? end : Plug(i);
                var lift = held == i ? 0.028f : linked[i] ? 0.016f : Floor;
                var from = terminal + new Vector2(0.02f, 0);
                var d = tip - from;
                Add(parts, "wire_socket", Socket(i), Floor, Colors[i]);
                Add(parts, "wire_gland", terminal);
                Add(parts, "wire_cable", (from + tip) / 2, held == i ? 0.022f : 0.011f, Colors[i], AngleOf(d), new Vector2(d.magnitude, 1));
                Add(parts, "wire_plug", tip, lift, Colors[i]);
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
            Add(parts, "crank_wheel", Center, Floor, null, angle - 90);
            Add(parts, "crank_knob", Handle, 0.022f, Held ? Yellow : Red);
            Add(parts, "crank_arrow", Center);
            // A column of pilot lamps shows how far it got.
            for (int i = 0; i < 8; i++)
                Add(parts, "panel_lamp", new Vector2(-0.22f, -0.15f + i * 0.032f), Floor, i < Mathf.FloorToInt(Progress * 8) ? Green : Dim);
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
            Add(parts, "bar_case", new Vector2(0, 0.055f));
            if (Progress > 0)
                Add(parts, "bar_fill", new Vector2(-0.215f + 0.215f * Progress, 0.055f), Floor, Green, 0, new Vector2(0.43f * Progress, 1));
            Add(parts, "usb_port", Port);
            Add(parts, "panel_lamp", Port + new Vector2(0.077f, 0.032f), Floor + 0.036f, inside ? Green : Red);
            Add(parts, "usb_drive", drive, 0.012f, Held ? Yellow : Blue);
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
            home = new[] { new Vector2(-0.18f, 0.05f), new Vector2(0.18f, 0.05f), new Vector2(0, 0.055f) }.Take(count).ToArray();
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
            Add(parts, "trash_chute", Chute);
            for (int i = 0; i < home.Length; i++)
                if (!gone[i]) Add(parts, "trash_bag", held == i ? at : home[i], held == i ? 0.028f : 0.004f, null, i * 14 - 14);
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
            Add(parts, "dial_plate", Center);
            Add(parts, "dial_knob", Center, Floor, null, angle);

            const float bottom = -0.15f, height = 0.24f, x = 0.14f;
            var color = onTarget > 0 ? Green : Red;
            var level = height * value / Max;
            Add(parts, "thermo_case", new Vector2(x, bottom));
            Add(parts, "thermo_bulb", new Vector2(x, bottom - 0.008f), Floor, color);
            Add(parts, "thermo_liquid", new Vector2(x, bottom), Floor, color, 0, new Vector2(1, Mathf.Max(0.002f, level)));
            Add(parts, "thermo_mark", new Vector2(x, bottom + height * target / Max), 0.012f, Green);
        }
    }
}
