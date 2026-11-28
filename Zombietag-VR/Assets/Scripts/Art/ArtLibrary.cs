// Every model and material of the 3D look, collected by the editor (ArtSetup) into Resources so they ship in builds.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ZombieTag.Art
{
    public sealed class ArtLibrary : ScriptableObject
    {
        public const string ResourcePath = "Art/ArtLibrary";

        public List<GameObject> models = new List<GameObject>();
        public List<Material> materials = new List<Material>();
        public VolumeProfile post;

        public static ArtLibrary Load()
        {
            var a = Resources.Load<ArtLibrary>(ResourcePath);
            if (a == null) throw new System.InvalidOperationException("ArtLibrary missing: run Zombie Tag > Setup Project");
            return a;
        }

        public GameObject Model(string name) => models.Find(m => m != null && m.name == name);

        public Material Mat(string name) => materials.Find(m => m != null && m.name == name);

        /** Instantiates a model under a new pivot (the import's own axis fix stays on the child). */
        public GameObject Spawn(string name, Transform parent, Vector3 position, float yaw = 0)
        {
            var pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            var prefab = Model(name);
            if (prefab == null) { Debug.LogError($"[Art] model {name} is missing"); return pivot; }
            var model = Instantiate(prefab, pivot.transform, false);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var ours = mats[i] != null ? Mat(mats[i].name) : null;
                    if (ours != null) mats[i] = ours;
                }
                r.sharedMaterials = mats;
            }
            return pivot;
        }
    }
}
