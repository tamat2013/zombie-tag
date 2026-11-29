// Comfort vignette: the edges of the view go dark while the player is moved by the stick, which eases motion sickness.
using UnityEngine;

namespace ZombieTag.Run
{
    public sealed class ComfortVignette
    {
        const float Distance = 0.3f, Size = 2.4f;

        readonly MeshRenderer renderer;
        readonly Material material;
        readonly float strength;
        readonly Color wash;
        float shown;

        /** `edge` and `wash` color the edges and the whole view; the comfort vignette is plain black. */
        public ComfortVignette(Transform head, float strength, Color? edge = null, Color? wash = null)
        {
            this.strength = strength;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Vignette";
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(head, false);
            quad.transform.localPosition = new Vector3(0, 0, Distance);
            quad.transform.localScale = new Vector3(Size, Size, 1);
            material = new Material(Resources.Load<Shader>("Art/Vignette"));
            material.SetFloat("_Tangent", Size / Distance);
            material.SetColor("_Color", edge ?? Color.black);
            this.wash = wash ?? Color.clear;
            // A zombie's filter stays under the HUD, as in the regular game.
            if (wash.HasValue) material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 1;
            renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.enabled = false;
        }

        /** Fades in and out over a quarter of a second, so it is felt and not seen switching. */
        public void Show(bool on, float seconds)
        {
            shown = Mathf.MoveTowards(shown, on ? 1 : 0, seconds * 4);
            renderer.enabled = shown > 0;
            material.SetFloat("_Amount", shown * strength);
            material.SetColor("_Wash", new Color(wash.r, wash.g, wash.b, wash.a * shown));
        }
    }
}
