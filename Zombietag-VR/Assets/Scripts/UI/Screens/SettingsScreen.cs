// Settings. The "General" tab is the desktop screen of the regular game (src/screens/SettingsScreen.tsx); the "VR" tab
// holds what only a headset has: spatial audio, turning, walking direction, comfort, jumping and the flashlight hand.
// The rating card comes with accounts.
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;

namespace ZombieTag.UI
{
    public static class SettingsScreen
    {
        static readonly (string Icon, string Sound, string Label)[] Tests =
        {
            ("skull-outline", "groan", "Groan"), ("tooth-outline", "bite", "Bite"), ("medical-bag", "heal", "Heal"),
            ("circle-slice-8", "stoneHit", "Stone"), ("heart-pulse", "heartbeat", "Heartbeat"), ("alarm-light-outline", "released", "Alarm"),
        };

        /** `redraw` builds the screen again after a change; `play` plays a sound by its id. */
        public static void Build(VisualElement content, bool vrTab, Action<bool> tab, Action redraw, Action<string> play, Action back)
        {
            Shell.Header(content, "Settings", back);

            var tabs = Row(content).Bottom(14);
            Chip(tabs, "General", T("General"), !vrTab, () => tab(false));
            Chip(tabs, "VR", "VR", vrTab, () => tab(true));
            tabs.Gap(8);

            var desk = Row(content);
            desk.Flex();
            if (vrTab) Vr(desk, redraw);
            else General(desk, redraw, play);
            desk.Gap(28);
        }

        static void General(VisualElement desk, Action redraw, Action<string> play)
        {
            var sound = Settings.Sound;
            void Save()
            {
                Settings.SaveSound();
                redraw();
            }

            var left = Box(desk).Size(460, -1);
            var volumes = Card(left);
            Toggle(volumes, "Mute all", "Mute all", "Turns off music and effects without losing your volume levels",
                sound.Muted ? "volume-off" : "volume-high", sound.Muted, () => { sound.Muted = !sound.Muted; Save(); });
            Divider(volumes);
            var list = Box(volumes);
            Volume(list, "Music", "music", sound.Music, sound.Muted, v => { sound.Music = v; Save(); });
            Volume(list, "Sound effects", "flash", sound.Sfx, sound.Muted, v => { sound.Sfx = v; Save(); play("click"); });
            list.Gap(10);

            var language = Card(left);
            language.style.flexGrow = 1;
            var head = Row(language, Align.Center).Bottom(10);
            Icon(head, "earth", 22, Blue);
            Text(head, "Language", 16, 800);
            head.Gap(8);
            var wrap = Row(language).Top(8);
            wrap.style.flexWrap = Wrap.Wrap;
            wrap.style.justifyContent = Justify.FlexStart;
            foreach (var l in Settings.Data.Languages["languages"])
            {
                var code = (string)l["code"];
                var chip = Chip(wrap, "lang-" + code, $"{code.ToUpperInvariant()} · {(string)l["name"]}", code == Settings.Language,
                    () => { Settings.Language = code; redraw(); });
                chip.style.marginBottom = 8;
                if (Kit.Rtl) chip.style.marginLeft = 8;
                else chip.style.marginRight = 8;
            }
            Text(language, "Settings are saved on this device.", 14, 400, Dim, true).Top(2);
            left.Gap(14);

            var right = Box(desk);
            right.Flex();
            var effects = Card(right);
            Toggle(effects, "Footsteps", "Footsteps", "Your steps and the zombies' steps", "shoe-print", sound.Footsteps, () =>
            {
                sound.Footsteps = !sound.Footsteps;
                Save();
                if (sound.Footsteps) play("step1");
            });
            Divider(effects);
            Toggle(effects, "Vibration", "Vibration", "Vibrate when bitten, curing or using an ability", "vibrate", sound.Vibration, () =>
            {
                sound.Vibration = !sound.Vibration;
                Save();
            });

            var tests = Card(right);
            tests.style.flexGrow = 1;
            Text(tests, "Try sounds", 16, 800).Bottom(10);
            var row = Row(tests);
            row.style.flexGrow = 1;
            foreach (var (icon, id, label) in Tests)
            {
                var button = Box(row).Round(Radius("md")).Fill(Panel).Border(1, Line).Center().Button("sound-" + id, () => play(id), 0);
                button.Flex();
                Icon(button, icon, 30, Main);
                Text(button, label, 11, 800, Dim, true, false);
                button.Gap(8);
            }
            row.Gap(10);
            right.Gap(14);
        }

        static void Vr(VisualElement desk, Action redraw)
        {
            var vr = Settings.Vr;
            var data = Settings.Data.Vr;
            void Save()
            {
                Settings.SaveVr();
                redraw();
            }

            var left = Box(desk).Size(460, -1);

            var sound = Card(left);
            Heading(sound, "volume-high", "Sound");
            Toggle(sound, "Spatial audio", "Spatial audio", "Sounds come from their direction, muffled behind you and behind walls",
                "ear-hearing", vr.SpatialAudio, () => { vr.SpatialAudio = !vr.SpatialAudio; Save(); });

            var movement = Card(left);
            Heading(movement, "walk", "Movement");
            var list = Box(movement);
            Choices(list, "Turning", new[] { ("Snap", !vr.SmoothTurn, (Action)(() => { vr.SmoothTurn = false; Save(); })),
                ("Smooth", vr.SmoothTurn, () => { vr.SmoothTurn = true; Save(); }) });
            if (vr.SmoothTurn)
                Choices(list, "Turn speed", data["turnSpeeds"].Select(s =>
                {
                    var value = (int)s["value"];
                    return ((string)s["label"], vr.TurnSpeed == value, (Action)(() => { vr.TurnSpeed = value; Save(); }));
                }).ToArray());
            else
                Choices(list, "Turn angle", data["snapAngles"].Select(a =>
                {
                    var value = (int)a;
                    return (value + "°", vr.SnapAngle == value, (Action)(() => { vr.SnapAngle = value; Save(); }));
                }).ToArray());
            Choices(list, "Walk toward", new[] { ("Head", !vr.WalkByHand, (Action)(() => { vr.WalkByHand = false; Save(); })),
                ("Left hand", vr.WalkByHand, () => { vr.WalkByHand = true; Save(); }) });
            list.Gap(10);
            left.Gap(14);

            var right = Box(desk);
            right.Flex();
            var comfort = Card(right);
            Heading(comfort, "shield-check-outline", "Comfort");
            Toggle(comfort, "Comfort vignette", "Comfort vignette", "Darkens the edges while you move, against dizziness",
                "blur", vr.Vignette, () => { vr.Vignette = !vr.Vignette; Save(); });
            Divider(comfort);
            Toggle(comfort, "Seated mode", "Seated mode", "Play sitting down: your view is raised to standing height",
                "seat-outline", vr.Seated, () => { vr.Seated = !vr.Seated; Save(); });
            Divider(comfort);
            var jump = Toggle(comfort, "Real jumps", "Real jumps", "A real hop jumps over low things",
                "arrow-up-bold", vr.RealJump && !vr.Seated, () => { vr.RealJump = !vr.RealJump; Save(); });
            if (vr.Seated)
            {
                // No hopping from a chair.
                jump.userData = null;
                jump.NotYet();
            }

            var hands = Card(right);
            Heading(hands, "flashlight", "Flashlight hand");
            var row = Row(hands);
            Chip(row, "flashlight-left", T("Left hand"), vr.LeftFlashlight, () => { vr.LeftFlashlight = true; Save(); });
            Chip(row, "flashlight-right", T("Right hand"), !vr.LeftFlashlight, () => { vr.LeftFlashlight = false; Save(); });
            row.Gap(8);
            right.Gap(14);
        }

        static void Heading(VisualElement card, string icon, string title)
        {
            var head = Row(card, Align.Center).Bottom(10);
            Icon(head, icon, 22, Blue);
            Text(head, title, 16, 800);
            head.Gap(8);
        }

        static void Choices(VisualElement parent, string title, (string Label, bool Active, Action Choose)[] options)
        {
            var row = Row(parent, Align.Center).Size(-1, 40);
            Text(row, title, 14, 700, Main, false, false).Size(130, -1);
            var chips = Row(row, Align.Center);
            foreach (var option in options)
                Chip(chips, title + "-" + option.Label, T(option.Label), option.Active, option.Choose);
            chips.Gap(8);
            row.Gap(8);
        }

        static VisualElement Toggle(VisualElement parent, string key, string title, string subtitle, string icon, bool value, Action flip)
        {
            var row = Row(parent, Align.Center).Button(key, flip);
            row.style.minHeight = 44;
            var round = Box(row).Size(34, 34).Round(17).Fill(Toxic).Center();
            Icon(round, icon, 20, Ink);
            var words = Box(row);
            words.Flex();
            Text(words, title, 16, 700);
            Text(words, subtitle, 12, 400, Dim).Top(2);
            var track = Box(row).Size(54, 30).Round(15).Fill(value ? Toxic : Black(0.35f));
            Box(track).Size(24, 24).Round(12).Fill(Color.white).Place(value ? (float?)null : 2, 3, value ? 2 : (float?)null);
            row.Gap(12);
            return row;
        }

        static void Volume(VisualElement parent, string title, string icon, double value, bool disabled, Action<double> change)
        {
            var steps = (int)Settings.Data.Settings["volumeSteps"];
            var level = (int)Math.Round(value * steps);
            var row = Row(parent, Align.Center).Size(-1, 40);
            if (disabled) row.style.opacity = 0.45f;
            var round = Box(row).Size(34, 34).Round(17).Fill(Toxic).Center();
            Icon(round, icon, 20, Ink);
            Text(row, title, 14, 700, Main, false, false).Size(118, -1);
            Step(row, title + "+", "+", () => change(Math.Min(steps, level + 1) / (double)steps));

            // Bars fill from the right, matching the Hebrew reading direction.
            var track = Row(row, Align.FlexEnd).Size(-1, 40);
            track.Flex();
            for (var i = steps; i >= 1; i--)
            {
                var n = i;
                var hit = Box(track).Size(-1, 40).Button($"{title}-{n}", () => change(n == level ? 0 : n / (double)steps));
                hit.Flex();
                hit.style.alignItems = Align.Center;
                hit.style.justifyContent = Justify.FlexEnd;
                var bar = Box(hit).Round(3).Fill(n <= level ? Toxic : PanelLight).Size(-1, 10 + n * 2.4f);
                bar.style.width = Length.Percent(70);
            }

            Step(row, title + "-", "−", () => change(Math.Max(0, level - 1) / (double)steps));
            Raw(row, $"{level * 100 / steps}%", 14, 800, Toxic, false, false).Size(44, -1);
            row.Gap(8);
        }

        static void Step(VisualElement parent, string key, string label, Action press)
        {
            var step = Box(parent).Size(40, 40).Round(Radius("sm")).Fill(PanelLight).Border(1, Line).Center().Button(key, press);
            Raw(step, label, 22, 800, Main, true, false);
        }
    }
}
