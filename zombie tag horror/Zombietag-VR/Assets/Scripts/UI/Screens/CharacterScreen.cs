// "My character": how the player looks to others in a match. The choices are on the page and the character stands in
// 3D in front of the other half of the screen. "My skins" has the button that opens it.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Art;
using ZombieTag.Core;
using ZombieTag.Run;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;
using Avatar = ZombieTag.Play.Avatar;

namespace ZombieTag.UI
{
    public sealed class CharacterScreen
    {
        /** The page point the character's feet stand on, how far in front of the screen, and how big it is. */
        const float FeetX = 1034, FeetY = 746, Depth = 0.5f, ModelScale = 0.62f;
        const float ListWidth = 520;

        readonly GameData data = Settings.Data;
        readonly Dictionary<string, Label> values = new Dictionary<string, Label>();
        Avatar avatar;
        AvatarLook look;
        GameObject preview;
        float turn;
        int biteStep;

        JArray Choices => (JArray)data.Character["rows"];

        public void Build(VisualElement content, MenuPanel panel, Action done)
        {
            var character = data.Character;
            Shell.Header(content, (string)character["title"], done);
            values.Clear();
            avatar = AvatarLook.Saved(data);

            var list = Card(content).Size(ListWidth, -1);
            list.style.alignSelf = Kit.Rtl ? Align.FlexEnd : Align.FlexStart;
            foreach (var choice in Choices)
            {
                var id = (string)choice["id"];
                var row = Row(list, Align.Center).Size(-1, 34);
                Text(row, (string)choice["label"], 14, 700, Main, false, false).Size(150, -1);
                Arrow(row, id + ":prev", "chevron-left", () => Change(id, -1));
                values[id] = Raw(row, "", 14, 500, Toxic, true, false);
                values[id].Flex();
                Arrow(row, id + ":next", "chevron-right", () => Change(id, 1));
                row.Gap(8);
            }
            list.Gap(4);

            var buttons = Row(content).Size(ListWidth, -1).Top(12);
            buttons.style.alignSelf = list.style.alignSelf;
            Action(buttons, "Random", (string)character["random"], Panel, Main, () =>
            {
                avatar = Avatar.Random(Guid.NewGuid().ToString(), AvatarLook.Rows(data));
                Changed();
            });
            Action(buttons, "Bite", (string)character["bite"], Panel, Main, PreviewBite);
            Action(buttons, "Done", (string)character["done"], Toxic, Ink, done);
            buttons.Gap(10);

            var help = Text(content, (string)character["help"], 12, 400, Muted).Top(8);
            help.style.width = ListWidth;
            help.style.alignSelf = list.style.alignSelf;

            // The page is mirrored in right-to-left languages, and the character moves to the other side with it.
            Spawn(panel.World(Kit.Rtl ? MenuPanel.Width - FeetX : FeetX, FeetY, Depth));
            Changed();
        }

        static void Arrow(VisualElement row, string key, string icon, Action press)
        {
            var button = Box(row).Size(40, 32).Round(Radius("sm")).Fill(PanelLight).Border(1, Line).Center().Button(key, press);
            Icon(button, icon, 22, Main, true);
        }

        static void Action(VisualElement row, string key, string english, Color fill, Color ink, Action press)
        {
            var button = Box(row).Size(-1, 46).Round(Radius("md")).Fill(fill).Border(2, White(0.12f)).Center().Button(key, press);
            button.Flex();
            Text(button, english, 15, 800, ink, true, false);
        }

        void Spawn(Vector3 feet)
        {
            Close();
            var art = ArtLibrary.Load();
            preview = new GameObject("Preview");
            preview.transform.position = feet;
            preview.transform.localScale = Vector3.one * ModelScale;
            var body = art.Spawn("character", preview.transform, Vector3.zero);
            body.transform.localPosition = Vector3.zero;
            look = new AvatarLook(art, data, body);
            var anim = body.GetComponentInChildren<Animation>();
            if (anim != null && anim["Idle"] != null)
            {
                anim["Idle"].wrapMode = WrapMode.Loop;
                anim.Play("Idle");
            }
            var lamp = new GameObject("Key Light").AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.intensity = 1.1f;
            lamp.transform.SetParent(preview.transform, false);
            lamp.transform.rotation = Quaternion.Euler(30, 25, 0);
            turn = 0;
            biteStep = 0;
        }

        /** Faces the player, swinging far enough to see the sides; `stick` turns it all the way round. */
        public void Update(float stick)
        {
            if (preview == null) return;
            turn += stick * 140 * Time.deltaTime;
            preview.transform.rotation = Quaternion.Euler(0, 180 + 18 + turn + Mathf.Sin(Time.time * 0.45f) * 60, 0);
        }

        public void Close()
        {
            if (preview != null) UnityEngine.Object.Destroy(preview);
            preview = null;
            look?.Destroy();
            look = null;
        }

        void Change(string id, int delta)
        {
            avatar.Step(id, delta);
            Changed();
        }

        void Changed()
        {
            PlayerPrefs.SetString(AvatarLook.SaveKey, avatar.ToString());
            PlayerPrefs.Save();
            foreach (var choice in Choices)
            {
                var id = (string)choice["id"];
                // A plain shirt takes its color from the game's skin, so there is no top color to choose.
                values[id].text = id == "topColor" && avatar["top"] == 0 ? "-" : T((string)choice["options"][avatar[id]]);
            }
            // The shirt is the game skin's own; the editor shows the player's selected skin.
            var skin = ProfileStore.Shop.FindSkin(Shell.Profile, (string)Shell.Profile["selectedSkinId"]);
            look.Apply(avatar, Kit.Hex((string)skin["body"]), Kit.Hex((string)skin["accent"]),
                ZombieTag.Play.Costume.For(Settings.Data.Costumes, Settings.Data.Outfits, skin, (string)Shell.Profile["equippedOutfit"]));
        }

        /** Shows what a bite does: the fresh wound on a zombie, then the scar once healed, then clean again. */
        void PreviewBite()
        {
            biteStep = (biteStep + 1) % 3;
            if (biteStep == 1)
            {
                look.Bite("Bite_Neck_L");
                look.Bite("Bite_Arm_R");
                look.Tone(true);
            }
            else if (biteStep == 2)
            {
                look.Heal();
                look.Tone(false);
            }
            else
            {
                look.Clear();
                look.Tone(false);
            }
            turn = 0;
        }
    }
}
