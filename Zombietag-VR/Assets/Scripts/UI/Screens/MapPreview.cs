// The small top-down drawing of a map (src/components/MapPreview.tsx): one pixel per tile, scaled up sharp.
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Core;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;

namespace ZombieTag.UI
{
    public static class MapPreview
    {
        static readonly Dictionary<string, Texture2D> drawn = new Dictionary<string, Texture2D>();

        public static VisualElement Draw(VisualElement parent, JToken map, float width)
        {
            var element = Box(parent).Size(width, width * (int)map["height"] / (int)map["width"]).Round(4);
            element.style.flexShrink = 0;
            element.style.backgroundImage = new StyleBackground(Picture(map));
            return element;
        }

        static Texture2D Picture(JToken json)
        {
            var id = (string)json["id"];
            if (drawn.TryGetValue(id, out var texture) && texture != null) return texture;
            var map = GameMap.FromJson(json, Settings.Data.Maps["asciiToTile"]);
            var pixels = new Color32[map.Width * map.Height];
            for (var y = 0; y < map.Height; y++)
                for (var x = 0; x < map.Width; x++)
                    // Row 0 of a texture is its bottom.
                    pixels[(map.Height - 1 - y) * map.Width + x] = TileColor(map.Tiles[y * map.Width + x]);
            texture = new Texture2D(map.Width, map.Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return drawn[id] = texture;
        }
    }
}
