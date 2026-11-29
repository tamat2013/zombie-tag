// Every skin and outfit of the shop has a 3D look (VR only), made of meshes that exist and fit the headset.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieTag.Art;
using ZombieTag.Core;
using ZombieTag.Play;

namespace ZombieTag.Tests
{
    public sealed class CostumeTests
    {
        static GameData Load()
        {
            var dir = Path.Combine(Application.dataPath, "Shared");
            var files = new Dictionary<string, string>();
            foreach (var path in Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories))
                files[Path.GetRelativePath(dir, path).Replace('\\', '/')] = File.ReadAllText(path);
            return GameData.Parse(files);
        }

        static Dictionary<string, SkinnedMeshRenderer> Meshes() =>
            ArtLibrary.Load().Model("costumes").GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r => r.name);

        [Test]
        public void EverySkinWearsMeshesThatExist()
        {
            var data = Load();
            var meshes = Meshes();
            foreach (var skin in data.Skins["skins"])
                foreach (var piece in Costume.For(data.Costumes, data.Outfits, skin, null).Pieces)
                    Assert.IsTrue(meshes.ContainsKey(piece.Mesh), $"{skin["id"]}: {piece.Mesh}");
        }

        [Test]
        public void EveryOutfitShowsOnACharacter()
        {
            var data = Load();
            var meshes = Meshes();
            var plain = data.Skins["skins"][0];
            var bare = Costume.For(data.Costumes, data.Outfits, plain, null).Pieces.Select(p => p.Mesh).ToList();
            foreach (var outfit in data.Outfits["outfits"])
            {
                var worn = Costume.For(data.Costumes, data.Outfits, plain, (string)outfit["id"]).Pieces;
                Assert.IsTrue(worn.Any(p => !bare.Contains(p.Mesh)), $"{outfit["id"]} adds nothing");
                foreach (var piece in worn) Assert.IsTrue(meshes.ContainsKey(piece.Mesh), $"{outfit["id"]}: {piece.Mesh}");
            }
        }

        [Test]
        public void ADressedCharacterStaysWithinTheHeadsetsBudget()
        {
            var data = Load();
            var meshes = Meshes();
            var character = ArtLibrary.Load().Model("character").GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .ToDictionary(r => r.name);
            long Triangles(SkinnedMeshRenderer r) => (long)r.sharedMesh.triangles.Length / 3;
            // The most a player can have on: the heaviest skin with the heaviest outfit, over the body itself.
            var skins = data.Skins["skins"].Max(s => Costume.For(data.Costumes, data.Outfits, s, null).Pieces
                .Sum(p => Triangles(meshes[p.Mesh])));
            var outfits = data.Outfits["outfits"].Max(o => Costume.For(data.Costumes, data.Outfits, data.Skins["skins"][0], (string)o["id"]).Pieces
                .Sum(p => Triangles(meshes[p.Mesh])));
            var body = character.ContainsKey("Body") ? Triangles(character["Body"]) : 0;
            Assert.Greater(body, 0);
            Assert.LessOrEqual(body + skins + outfits, 15000);
        }
    }
}
