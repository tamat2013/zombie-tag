// Menu scene: the menus of the regular game on a big screen in front of the player. Everything is pressed by pointing
// (right controller or mouse) or by moving with the stick / arrow keys and pressing the trigger, A, Space or Enter.
using Newtonsoft.Json.Linq;
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using ZombieTag.Core;
using ZombieTag.Logic;
using ZombieTag.Services;
using ZombieTag.XR;

namespace ZombieTag.UI
{
    public sealed class MenuBootstrap : MonoBehaviour, IMenu
    {
        const float ScrollSpeed = 900;
        XRRig rig;
        MenuPanel panel;
        MenuAudio sound;
        HomeScreen home;
        CharacterScreen editor;
        ShopScreen shop;
        SkinsScreen skins;
        ProfileScreen profile;
        MapSelectScreen maps;
        AuthScreen auth;
        ResultsScreen results;
        LeaderboardScreen board;
        TournamentsScreen tournaments;
        LobbyScreen lobby;
        // The tournament the play flow is for, while `flow` is "tournament".
        string tournamentId;
        // Play flow: the mode being started, and the one to return to after a visit to the shop.
        string flow, resume;
        Scroller scroller;
        TouchScreenKeyboard headsetKeys;
        Page page = Page.Home;
        bool vrTab, stickHeld, editingCharacter;
        string keysFor;
        LineRenderer beam;
        InputAction press, point, trigger, up, down, left, right, back, leftStick, rightStick;

        /** The page on the screen (the screenshot tour looks at it). */
        public Page Current => page;
        public MenuPanel Panel => panel;

        void Start()
        {
            Kit.Refresh();
            rig = XRRig.Create(Vector3.zero, Kit.Bg);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);
            panel = MenuPanel.Create(rig, Kit.Bg);
            sound = new MenuAudio(transform);

            press = XRRig.Input("press", InputActionType.Button, "<Keyboard>/space", "<Keyboard>/enter", "<Gamepad>/buttonSouth", "<XRController>{RightHand}/primaryButton");
            point = XRRig.Input("point", InputActionType.Button, "<Mouse>/leftButton");
            trigger = XRRig.Input("trigger", InputActionType.Button, "<XRController>/{TriggerButton}");
            up = XRRig.Input("up", InputActionType.Button, "<Keyboard>/upArrow", "<Keyboard>/w", "<Gamepad>/dpad/up");
            down = XRRig.Input("down", InputActionType.Button, "<Keyboard>/downArrow", "<Keyboard>/s", "<Gamepad>/dpad/down");
            left = XRRig.Input("left", InputActionType.Button, "<Keyboard>/leftArrow", "<Keyboard>/a", "<Gamepad>/dpad/left");
            right = XRRig.Input("right", InputActionType.Button, "<Keyboard>/rightArrow", "<Keyboard>/d", "<Gamepad>/dpad/right");
            back = XRRig.Input("back", InputActionType.Button, "<Keyboard>/escape", "<XRController>{RightHand}/secondaryButton");
            leftStick = XRRig.Input("menuMove", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}");
            rightStick = XRRig.Input("menuTurn", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}");

            if (XRRig.HeadsetActive)
            {
                beam = new GameObject("Pointer").AddComponent<LineRenderer>();
                beam.material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Kit.Toxic };
                beam.widthMultiplier = 0.004f;
                beam.positionCount = 2;
            }
            if (Keyboard.current != null) Keyboard.current.onTextInput += TypedOnKeyboard;
            ProfileStore.Loaded += ProfileArrived;
            if (Account.Current == null) page = Page.Auth;
            else if (MatchChoice.Finished != null) page = Page.Results;
            Show(null);
            Announce();
            Connect();
        }

        static bool fetched; // the profile is asked for once in a run, and after signing in

        /** Reads the keys, then signs the saved player back in. */
        async void Connect()
        {
            await Account.Restore();
            if (this == null) return;
            var wanted = Account.Current == null ? Page.Auth : page == Page.Auth ? Page.Home : page;
            if (wanted != page) Reset(wanted);
            Show(panel.Selected?.name);
            if (fetched || Account.Current == null) return;
            fetched = true;
            await ProfileStore.Load();
        }

        /** The win or lose sound, once, when the results of a match come up. */
        void Announce()
        {
            var finished = MatchChoice.Finished;
            if (page != Page.Results || finished == null || finished.Heard) return;
            finished.Heard = true;
            sound.Play(finished.Result.Won ? "win" : "lose");
        }

        void ProfileArrived()
        {
            if (Account.Current == null)
            {
                if (page != Page.Auth) Open(Page.Auth);
            }
            else if (!Typing && editor == null) Redraw();
        }

        public async void SignedIn()
        {
            fetched = true;
            Open(Page.Home);
            await ProfileStore.Load();
        }

        public void SignOut()
        {
            Account.SignOut();
            Open(Page.Auth);
        }

        /** Opens a page afresh: its tab, filter and place in it start over. */
        public void Open(Page next)
        {
            Reset(next);
            Show(null);
        }

        void Reset(Page next)
        {
            page = next;
            editingCharacter = false;
            shop = null;
            skins = null;
            profile = null;
            maps = null;
            auth = null;
            results = null;
            board = null;
            tournaments = null;
            CloseLobby();
            if (next != Page.Results) MatchChoice.Finished = null;
            // Leaving the results for anything but the room's lobby leaves the room.
            if (next != Page.Results && next != Page.Lobby) RoomPresence.Leave();
            flow = null;
            resume = null;
            CloseKeys();
        }

        public void OpenShop(string tab)
        {
            var from = flow;
            Reset(Page.Shop);
            resume = from;
            shop = new ShopScreen(this, tab);
            Show(null);
        }

        public void EditCharacter()
        {
            editingCharacter = true;
            Show(null);
        }

        void CloseCharacter()
        {
            editingCharacter = false;
            Show("My character");
        }

        public void Toast(string english, bool good, string emoji = null) => panel.Toast(Kit.T(english), good, emoji);

        void Home() => Open(Page.Home);

        /** The first step of the play flow: the skin to play with. */
        void StartFlow(string mode)
        {
            Reset(Page.Skins);
            flow = mode;
            Show(null);
        }

        public void ChooseMap()
        {
            page = Page.MapSelect;
            CloseLobby();
            maps = new MapSelectScreen(this, flow == "tournament", flow == "obstacle");
            Show(null);
        }

        void CloseLobby()
        {
            lobby?.Close();
            lobby = null;
        }

        void PlayTournament(string id)
        {
            tournamentId = id;
            StartFlow("tournament");
        }

        void MapChosen(string mapId) => OpenLobby(mapId, flow);

        /** `room` is the code of an online room to go back into. */
        void OpenLobby(string mapId, string mode, string room = null)
        {
            Reset(Page.Lobby);
            flow = mode;
            LobbyScreen opened = null;
            opened = new LobbyScreen(this, mode == "tournament" ? tournamentId : null, mapId, () => StartMatch(mapId, mode, opened),
                value => PlayRoom(opened, value));
            lobby = opened;
            if (room != null)
            {
                RoomPresence.Release();
                opened.ReturnTo(room);
            }
            Show(null);
        }

        void StartMatch(string mapId, string mode, LobbyScreen setup)
        {
            var classic = mode == "classic";
            MatchChoice.BotCount = classic ? setup.BotCount : (int?)null;
            MatchChoice.DurationSec = classic ? setup.Minutes * 60 : (double?)null;
            MatchChoice.Rules = classic ? setup.Rules : null;
            MatchChoice.MapId = mapId;
            MatchChoice.Mode = mode;
            MatchChoice.TournamentId = mode == "tournament" ? tournamentId : null;
            MatchChoice.Difficulty = setup.Difficulty;
            MatchChoice.Roster = null;
            MatchChoice.Finished = null;
            SceneManager.LoadScene("Run");
        }

        /** The match of the room the player is in has started. */
        void PlayRoom(LobbyScreen from, JObject room)
        {
            from.Online.Keep();
            RoomPresence.Hold((string)room["code"], (string)ProfileStore.Current["uid"]);
            MatchChoice.MapId = (string)room["mapId"];
            MatchChoice.Mode = (string)room["mode"];
            MatchChoice.TournamentId = (string)room["tournamentId"];
            MatchChoice.Room = room;
            MatchChoice.Roster = null;
            MatchChoice.Finished = null;
            SceneManager.LoadScene("Run");
        }

        /** The first button of the results: the next knockout round, the tournament lobby, or the same map again. */
        void PlayAgain()
        {
            var finished = MatchChoice.Finished;
            var result = finished.Result;
            if (finished.RoomCode != null)
            {
                if (result.Mode == "tournament") tournamentId = MatchChoice.TournamentId;
                OpenLobby(result.MapId, result.Mode, finished.RoomCode);
                return;
            }
            if (result.Mode != "tournament")
            {
                OpenLobby(result.MapId, result.Mode == "obstacle" ? "obstacle" : "classic");
                return;
            }
            if (Tournaments.Outcome(result)?.Kind == "advance")
            {
                var next = MatchSetup.NextKnockout(finished.Roster, finished.LocalId, result.StartRole, UnityEngine.Random.Range(1, int.MaxValue));
                if (next != null)
                {
                    MatchChoice.Roster = next;
                    MatchChoice.Finished = null;
                    SceneManager.LoadScene("Run");
                    return;
                }
            }
            tournamentId = MatchChoice.TournamentId;
            OpenLobby(result.MapId, "tournament");
        }

        /** One step back, for the arrow of the header and the back button. */
        void Back()
        {
            if (editor != null) CloseCharacter();
            else if (page == Page.MapSelect) StartFlow(flow);
            else if (page == Page.Lobby) ChooseMap();
            else if (page == Page.Skins && flow == "tournament") Open(Page.Tournaments);
            else if (page == Page.Shop && resume != null) StartFlow(resume);
            else Home();
        }

        /** Builds the current page again, keeping `keep` selected. */
        void Show(string keep)
        {
            if (panel == null) return;
            editor?.Close();
            editor = null;
            home = null;
            Kit.Refresh();
            panel.Select(null);
            panel.Page.Clear();
            var inFlow = page == Page.MapSelect || page == Page.Lobby || (page == Page.Skins && flow != null && !editingCharacter);
            var plain = inFlow || page == Page.Auth || page == Page.Results;
            var content = plain ? Shell.Plain(panel.Page) : Shell.Build(panel.Page, page, Open);
            var first = "Back";
            if (page == Page.Auth)
            {
                auth ??= new AuthScreen(this);
                auth.Build(content);
                first = "submit";
            }
            else if (page == Page.Results)
            {
                results ??= new ResultsScreen(this, MatchChoice.Finished);
                results.Build(content, PlayAgain, Home);
                first = "again";
            }
            else if (page == Page.Settings)
            {
                SettingsScreen.Build(content, vrTab, tab =>
                {
                    vrTab = tab;
                    Redraw();
                }, Redraw, id => sound.Play(id), Back);
                first = vrTab ? "VR" : "General";
            }
            else if (page == Page.Shop)
            {
                shop ??= new ShopScreen(this);
                shop.Build(content, Back);
                first = ShopScreen.TabKey(shop.Tab);
            }
            else if (page == Page.Skins && editingCharacter)
            {
                editor = new CharacterScreen();
                editor.Build(content, panel, CloseCharacter);
                first = "height:next";
            }
            else if (page == Page.Skins)
            {
                skins ??= new SkinsScreen(this, flow);
                skins.Build(content, Back);
                first = flow != null ? "Continue to map select" : "item/" + (string)Shell.Profile["selectedSkinId"];
            }
            else if (page == Page.MapSelect)
            {
                maps.Build(content, Back, MapChosen);
                first = "Continue to lobby";
            }
            else if (page == Page.Lobby)
            {
                lobby.Build(content, Back);
                first = lobby.Course ? "Start run" : "Start match";
            }
            else if (page == Page.Tournaments)
            {
                tournaments ??= new TournamentsScreen(this, screen => this != null && page == Page.Tournaments && tournaments == screen, PlayTournament);
                tournaments.Build(content, Back);
                first = "tournaments/live";
            }
            else if (page == Page.Missions) first = MissionsScreen.Build(content, this, Back);
            else if (page == Page.Leaderboard)
            {
                board ??= new LeaderboardScreen(this, screen => this != null && page == Page.Leaderboard && board == screen);
                board.Build(content, Back);
                first = "board/xp";
            }
            else if (page == Page.Profile)
            {
                profile ??= new ProfileScreen(this);
                profile.Build(content, Back);
                first = profile.Editing != null ? "Save" : "tab/stats";
            }
            else
            {
                home = new HomeScreen();
                home.Build(content, () => StartFlow("classic"), () => Open(Page.Leaderboard), () => Open(Page.Tournaments), () => StartFlow("obstacle"));
                first = "Play now";
            }
            scroller = content.Query<VisualElement>().Where(e => e.userData is Scroller).First()?.userData as Scroller;
            panel.Select(panel.Find(keep ?? first) ?? panel.Find(first) ?? panel.Find("Back"));
        }

        public void Redraw() => Show(panel.Selected?.name);

        // ---- typing: the player's name, the sign in form, a room code or a friend ----

        OnlinePanel Online => lobby?.Online;

        bool Typing => profile?.Editing != null || Online?.Editing != null || auth != null && auth.Editing != AuthScreen.Field.None;

        string Typed => profile?.Editing ?? Online?.Value ?? auth.Value;

        void TypedOnKeyboard(char c)
        {
            if (!Typing || headsetKeys != null) return;
            if (c == '\b') Type(Typed.Length > 0 ? Typed.Substring(0, Typed.Length - 1) : "");
            else if (!char.IsControl(c)) Type(Typed + c);
        }

        void Type(string text)
        {
            if (profile?.Editing != null) profile.Type(text);
            else if (Online?.Editing != null) Online.Type(text);
            else auth.Type(text);
        }

        void FinishTyping()
        {
            if (profile?.Editing != null) profile.SaveName();
            else if (Online?.Editing != null) Online.Done();
            else auth.Done();
        }

        void CancelTyping()
        {
            if (profile?.Editing != null) profile.CancelEditing();
            else if (Online?.Editing != null) Online.Stop();
            else auth.Stop();
        }

        /** Keys while something is typed: a headset shows its own keyboard, a PC types straight into the field. */
        void UpdateTyping()
        {
            var field = auth?.Editing ?? AuthScreen.Field.None;
            var target = Online?.Editing ?? field.ToString();
            if (XRRig.HeadsetActive && TouchScreenKeyboard.isSupported)
            {
                if (headsetKeys != null && keysFor != target) CloseKeys(); // another field was pointed at
                if (headsetKeys == null)
                {
                    keysFor = target;
                    var kind = field == AuthScreen.Field.Email ? TouchScreenKeyboardType.EmailAddress : TouchScreenKeyboardType.Default;
                    headsetKeys = TouchScreenKeyboard.Open(Typed, kind, false, false, field == AuthScreen.Field.Password, false, "",
                        profile?.Editing != null ? ProfileScreen.NameLength : Online?.Editing != null ? Online.MaxLength : 0);
                }
                var status = headsetKeys.status;
                if (status == TouchScreenKeyboard.Status.Visible) Type(headsetKeys.text);
                else if (status == TouchScreenKeyboard.Status.Done)
                {
                    Type(headsetKeys.text);
                    headsetKeys = null;
                    FinishTyping();
                }
                else
                {
                    headsetKeys = null;
                    CancelTyping();
                }
                return;
            }
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) FinishTyping();
            else if (keys.escapeKey.wasPressedThisFrame) CancelTyping();
            else if (keys.tabKey.wasPressedThisFrame) auth?.Next();
        }

        void CloseKeys()
        {
            if (headsetKeys != null) headsetKeys.active = false;
            headsetKeys = null;
        }

        void Scroll()
        {
            if (scroller == null) return;
            var stick = XRRig.HeadsetActive ? rightStick.ReadValue<Vector2>().y : 0;
            if (Mathf.Abs(stick) > 0.3f) scroller.By(-stick * ScrollSpeed * Time.unscaledDeltaTime);
            var wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0;
            if (wheel != 0) scroller.By(-Mathf.Sign(wheel) * 80);
        }

        void Update()
        {
            if (panel == null) return;
            sound.Update();
            home?.Animate(Time.time);
            tournaments?.Tick();
            lobby?.Tick();
            editor?.Update(XRRig.HeadsetActive ? rightStick.ReadValue<Vector2>().x : 0);
            Scroll();
            if (Typing)
            {
                // Keys belong to the name now; only pointing still presses buttons.
                var at = Pointed();
                if (point.WasPressedThisFrame() || trigger.WasPressedThisFrame()) Activate(at);
                if (Typing) UpdateTyping();
                else CloseKeys();
                return;
            }

            var move = XRRig.HeadsetActive ? leftStick.ReadValue<Vector2>() : Vector2.zero;
            var flicked = move.magnitude > 0.65f && !stickHeld;
            stickHeld = move.magnitude > 0.4f;
            if (up.WasPressedThisFrame() || (flicked && move.y > 0.65f)) panel.Move(new Vector2(0, -1));
            if (down.WasPressedThisFrame() || (flicked && move.y < -0.65f)) panel.Move(new Vector2(0, 1));
            if (left.WasPressedThisFrame() || (flicked && move.x < -0.65f)) Side(-1);
            if (right.WasPressedThisFrame() || (flicked && move.x > 0.65f)) Side(1);
            if (page != Page.Home && page != Page.Auth && back.WasPressedThisFrame())
            {
                Back();
                return;
            }

            var pointed = Pointed();
            if (point.WasPressedThisFrame()) Activate(pointed);
            else if (trigger.WasPressedThisFrame()) Activate(pointed ?? panel.Selected);
            else if (press.WasPressedThisFrame()) Activate(panel.Selected);
        }

        /** What the controller or the mouse points at; pointing at something selects it. */
        VisualElement Pointed()
        {
            Ray ray;
            var moved = true;
            if (XRRig.HeadsetActive) ray = new Ray(rig.Right.position, rig.Right.forward);
            else if (Mouse.current != null)
            {
                ray = rig.Head.ScreenPointToRay(Mouse.current.position.ReadValue());
                // A mouse left lying still must not take the selection back from the arrow keys.
                moved = Mouse.current.delta.ReadValue() != Vector2.zero;
            }
            else return null;

            var onScreen = panel.Hit(ray, out var at, out var world);
            if (beam != null)
            {
                beam.SetPosition(0, rig.Right.position);
                beam.SetPosition(1, world);
                panel.ShowPointer(world, onScreen);
            }
            var pointed = onScreen ? panel.Pick(at) : null;
            if (pointed != null && moved) panel.Select(pointed);
            return pointed;
        }

        /** Left and right: change the value on an editor row, otherwise move along the page. */
        void Side(int delta)
        {
            var name = panel.Selected?.name;
            var split = name?.IndexOf(':') ?? -1;
            if (split < 0)
            {
                panel.Move(new Vector2(delta, 0));
                return;
            }
            // The arrow on that side of the row; right-to-left pages have "next" on the left.
            var next = (delta > 0) != Kit.Rtl;
            var arrow = panel.Find(name.Substring(0, split) + (next ? ":next" : ":prev"));
            if (arrow == null)
            {
                panel.Move(new Vector2(delta, 0));
                return;
            }
            panel.Select(arrow);
            Activate(arrow);
        }

        /** Presses an element of the page by its name, as the pointer would (the screenshot tour). */
        public void PressByName(string key)
        {
            var element = panel.Find(key);
            if (element == null) Debug.LogError("[Menu] Nothing to press called " + key);
            else Activate(element);
        }

        void Activate(VisualElement element)
        {
            if (!(element?.userData is Press pressed)) return;
            panel.Select(element);
            if (pressed.Click > 0) sound.Play("click", pressed.Click);
            pressed.Run?.Invoke();
        }

        void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= TypedOnKeyboard;
            ProfileStore.Loaded -= ProfileArrived;
            CloseKeys();
            editor?.Close();
            CloseLobby();
            foreach (var a in new[] { press, point, trigger, up, down, left, right, back, leftStick, rightStick }) a?.Dispose();
        }
    }
}
