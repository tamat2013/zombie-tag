// The character editor's choices, the places a bite lands and the character model that shows them.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ZombieTag.Play;

namespace ZombieTag.Tests
{
    public sealed class AvatarTests
    {
        static readonly AvatarRow[] Rows = { new AvatarRow("height", 5, 2), new AvatarRow("hair", 6, 1) };

        [Test]
        public void ALookIsSavedAndReadBack()
        {
            var look = new Avatar(Rows);
            look.Step("height", 1);
            look.Step("hair", -2);
            var read = Avatar.Parse(look.ToString(), Rows);
            Assert.AreEqual(3, read["height"]);
            Assert.AreEqual(5, read["hair"]);
        }

        [Test]
        public void ABadSaveKeepsTheStartingLook()
        {
            var read = Avatar.Parse("height=99;nothing=1;hair", Rows);
            Assert.AreEqual(2, read["height"]);
            Assert.AreEqual(1, read["hair"]);
        }

        [Test]
        public void ABotLooksTheSameEveryTime()
        {
            Assert.AreEqual(Avatar.Random("bot-3", Rows).ToString(), Avatar.Random("bot-3", Rows).ToString());
        }

        [Test]
        public void TheBiteIsOnTheSideTheZombieCameFrom()
        {
            Assert.IsTrue(BiteSpots.Reachable(0, 1).All(s => s.EndsWith("_R")));
            Assert.IsTrue(BiteSpots.Reachable(0, -1).All(s => s.EndsWith("_L")));
            Assert.Contains("Bite_Back", BiteSpots.Reachable(-1, 0));
            Assert.Contains("Bite_Chest", BiteSpots.Reachable(1, 0));
        }

        [Test]
        public void ANewBiteTakesAnUnmarkedPlace()
        {
            var marked = new List<string>();
            for (var seed = 0; seed < BiteSpots.Most; seed++) marked.Add(BiteSpots.Pick(1, 0, seed, marked));
            CollectionAssert.AllItemsAreUnique(marked);
        }

        [Test]
        public void AFullyMarkedCharacterIsBittenOnAnOldMark()
        {
            var marked = new List<string> { "Bite_Back", "Bite_Leg_L", "Bite_Chest" };
            for (var seed = 0; seed < 8; seed++) CollectionAssert.Contains(marked, BiteSpots.Pick(1, 0, seed, marked));
        }
    }
}

namespace ZombieTag.Tests
{
    public sealed class CharacterModelTests
    {
        [Test]
        public void TheMostDressedBittenCharacterFitsTheQuestBudget()
        {
            var model = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Art/Models/character.fbx");
            var tris = model.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>(true).ToDictionary(
                r => r.name,
                r => Enumerable.Range(0, r.sharedMesh.subMeshCount).Sum(i => (int)r.sharedMesh.GetIndexCount(i) / 3));
            int Most(string prefix) => tris.Where(t => t.Key.StartsWith(prefix)).Max(t => t.Value);
            // A hat is worn over short hair only.
            var hair = System.Math.Max(Most("Hair_"), tris["Hair_Short"] + Most("Hat_"));
            var total = tris["Body"] + tris["Gore"] + hair + Most("Top_") + tris["Beard"] + tris["Mustache"] + tris["Glasses"]
                + BiteSpots.All.Select(s => tris[s]).OrderByDescending(n => n).Take(BiteSpots.Most).Sum();
            UnityEngine.Debug.Log($"[budget] worst case {total} triangles");
            Assert.LessOrEqual(total, 15000);
        }

        [Test]
        public void TheCharacterCanChangeItsBuildAndFace()
        {
            var model = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Art/Models/character.fbx");
            var body = model.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>(true).First(r => r.name == "Body").sharedMesh;
            var keys = Enumerable.Range(0, body.blendShapeCount).Select(body.GetBlendShapeName).Select(n => n.Split('.').Last()).ToList();
            CollectionAssert.IsSubsetOf(new[] { "Heavy", "Thin", "FaceWide", "FaceSlim", "BigNose", "StrongJaw" }, keys);
        }
    }
}
