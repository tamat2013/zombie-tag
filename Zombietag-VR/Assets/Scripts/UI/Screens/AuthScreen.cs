// Sign up / log in, as the desktop screen of the regular game (src/screens/AuthScreen.tsx): the brand on one side, the
// language and the form on the other. Fields are typed with the keyboard of the headset or the PC.
using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Logic;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;
using static ZombieTag.UI.Widgets;

namespace ZombieTag.UI
{
    public sealed class AuthScreen
    {
        public enum Field { None, Name, Email, Password }

        const int NameLength = 16, TextLength = 64;

        readonly IMenu menu;
        bool register, busy;
        string name = "", email = "", password = "", error, notice;
        Label typing;

        /** The field being typed into. */
        public Field Editing { get; private set; }

        public AuthScreen(IMenu menu) => this.menu = menu;

        public string Value => Editing == Field.Name ? name : Editing == Field.Email ? email : Editing == Field.Password ? password : "";

        public void Edit(Field field)
        {
            Editing = field;
            menu.Redraw();
        }

        /** Replaces the text of the field being typed; the field is updated in place. */
        public void Type(string text)
        {
            if (Editing == Field.None) return;
            var max = Editing == Field.Name ? NameLength : TextLength;
            if (text.Length > max) text = text.Substring(0, max);
            if (Editing == Field.Name) name = text;
            else if (Editing == Field.Email) email = text;
            else password = text;
            if (typing != null) typing.text = Shown(Editing) + "|";
        }

        /** Enter: on to the next field, and from the password into the game. */
        public void Done()
        {
            if (Editing == Field.Password) Submit();
            else if (Editing != Field.None) Edit(Editing + 1);
        }

        public void Next()
        {
            if (Editing != Field.None) Edit(Editing == Field.Password ? (register ? Field.Name : Field.Email) : Editing + 1);
        }

        public void Stop() => Edit(Field.None);

        string Shown(Field field) => field == Field.Name ? name : field == Field.Email ? email : new string('•', password.Length);

        public async void Submit()
        {
            if (busy) return;
            Editing = Field.None;
            error = notice = null;
            if (register && name.Trim().Length < 2)
            {
                error = "Choose a player name (at least 2 characters)";
                menu.Redraw();
                return;
            }
            await Run(async () =>
            {
                if (register) await Account.SignUp(email, password, name);
                else await Account.SignIn(email, password);
                menu.SignedIn();
            });
        }

        async void Guest()
        {
            if (busy) return;
            Editing = Field.None;
            error = notice = null;
            await Run(async () =>
            {
                await Account.SignInGuest();
                menu.SignedIn();
            });
        }

        async void Forgot()
        {
            if (busy) return;
            Editing = Field.None;
            error = notice = null;
            await Run(async () =>
            {
                var sentTo = await Account.ResetPassword(email);
                notice = $"Reset link sent to {sentTo}. Check your inbox and spam folder.";
            });
        }

        async Task Run(Func<Task> what)
        {
            busy = true;
            menu.Redraw();
            try
            {
                await what();
            }
            catch (AuthError e)
            {
                error = Accounts.Message(Settings.Data.Auth, e.Code);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                error = "Unexpected error";
            }
            busy = false;
            menu.Redraw();
        }

        void Mode(bool toRegister)
        {
            register = toRegister;
            error = notice = null;
            Editing = Field.None;
            menu.Redraw();
        }

        public void Build(VisualElement content)
        {
            typing = null;
            var row = Row(content, Align.Center);
            row.Flex();
            var left = Box(row).Center();
            left.Flex();
            Hero(left);
            var right = Box(row).Center();
            right.Flex();
            var column = Box(right).Size(440, -1);
            Language(column);
            Form(column);
            column.Gap(14);
            row.Gap(56);
        }

        static void Hero(VisualElement parent)
        {
            var skins = Settings.Data.Skins["skins"];
            var characters = Row(parent, Align.FlexEnd).Bottom(8);
            Drawings.Character(characters, skins[0], 64);
            Drawings.Character(characters, skins[9], 78, null, true);
            Drawings.Character(characters, skins[1], 64);
            characters.Gap(14);
            var title = Text(parent, "Zombie Outbreak", 44, 900, Toxic, true);
            title.style.textShadow = new TextShadow { offset = new Vector2(0, 5), color = ToxicDark };
            Text(parent, "Survive 10 minutes... or become one of them", 15, 400, Dim, true).Top(6);
        }

        static VisualElement Panelled(VisualElement parent)
        {
            return Box(parent).Fill(Panel).Round(Radius("lg")).Pad(18).BorderBottom(6, Black(0.35f));
        }

        void Language(VisualElement parent)
        {
            var card = Panelled(parent);
            Text(card, register ? "Which language do you want to play in?" : "Language", 13, 700, Dim).Bottom(6);
            var wrap = Row(card);
            wrap.style.flexWrap = Wrap.Wrap;
            // The code alone, as the compact picker of the regular game, so the whole screen fits the panel.
            foreach (var l in Settings.Data.Languages["languages"])
            {
                var code = (string)l["code"];
                var on = code == Settings.Language;
                var tag = Box(wrap).Size(42, 30).Round(10).Fill(on ? Toxic : Panel).Border(2, on ? ToxicDark : White(0.1f)).Center()
                    .Button("lang-" + code, () =>
                    {
                        Settings.Language = code;
                        menu.Redraw();
                    });
                Raw(tag, code.ToUpperInvariant(), 14, 800, on ? Ink : Main, true, false).style.overflow = Overflow.Visible;
                tag.style.marginBottom = 6;
                if (Kit.Rtl) tag.style.marginLeft = 6;
                else tag.style.marginRight = 6;
            }
        }

        void Form(VisualElement parent)
        {
            var card = Panelled(parent);
            Tabs(card, "mode", new[] { "login", "register" }, new[] { "Log in", "Sign up" }, register ? "register" : "login",
                id => Mode(id == "register"), Toxic);
            if (register) Input(card, Field.Name, "Player name", "e.g. ZombieHunter");
            Input(card, Field.Email, "Email", "you@example.com");
            Input(card, Field.Password, "Password", "At least 6 characters");
            if (!register)
            {
                var forgot = Box(card).Top(8).Button("Forgot password?", busy ? (Action)null : Forgot);
                forgot.style.alignSelf = Kit.Rtl ? Align.FlexStart : Align.FlexEnd;
                Text(forgot, "Forgot password?", 13, 800, Toxic, false, false).style.overflow = Overflow.Visible;
            }
            if (error != null) Text(card, error, 14, 800, Blood).Top(10);
            if (notice != null) Text(card, notice, 14, 800, Toxic).Top(10);
            var title = busy ? "..." : register ? "Create account" : "Enter game";
            PushButton(card, "submit", title, Look.Primary, busy ? (Action)null : Submit).Top(12);
            PushButton(card, "guest", "Continue as guest (no account)", Look.Dark, busy ? (Action)null : Guest, true).Top(8);
            if (!Account.Online)
                Text(card, "Offline mode: Firebase is not set up, so your account is saved on this device only and matches are played against bots. See the README to set it up.",
                    12, 400, Muted).Top(8);
        }

        void Input(VisualElement parent, Field field, string title, string placeholder)
        {
            Text(parent, title, 13, 700, Dim).Top(8).Bottom(4);
            var on = Editing == field;
            var box = Box(parent).Size(-1, 44).Fill(Black(0.35f)).Round(Radius("md")).Border(2, on ? Toxic : White(0.12f)).Pad(16, 0)
                .Button("field/" + field, () => Edit(field));
            box.style.justifyContent = Justify.Center;
            var value = Shown(field);
            var label = Raw(box, on ? value + "|" : value.Length > 0 ? value : T(placeholder), 16, 400, on || value.Length > 0 ? Main : Muted, false, false);
            // Addresses and passwords read left to right in every language.
            if (field != Field.Name && (on || value.Length > 0)) label.languageDirection = LanguageDirection.LTR;
            if (on) typing = label;
        }
    }
}
