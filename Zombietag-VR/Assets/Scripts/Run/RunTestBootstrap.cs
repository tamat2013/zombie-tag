// Run scene, stage 1 test: builds a built-in map from its tiles as a dark gray-box level and lets you walk it
// in first person with the engine's survivor speed and tile collision. It proves the headset, tracking,
// controls, scale (1 tile = 1.5 m) and data pipeline on a real Quest. Stage 6 replaces it with the real run.
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using ZombieTag.Services;
using ZombieTag.XR;

namespace ZombieTag.Run
{
    public sealed class RunTestBootstrap : MonoBehaviour
    {
        public const float MetersPerTile = 1.5f; // VR_METERS_PER_TILE: presentation only, balance stays in tiles
        public string mapId = "hospital";

        string[] rows;
        int width, height;
        float tilePx, radiusTiles, speedTilesPerSec;
        XRRig rig;
        InputAction move, turn, back;
        bool turnReady = true;

        void Start()
        {
            var data = SharedDataBundle.Load();
            tilePx = (float)data.Num("TILE");
            radiusTiles = (float)data.Num("PLAYER_RADIUS") / tilePx;
            speedTilesPerSec = (float)data.Num("SURVIVOR_SPEED") / tilePx;

            JToken map = null;
            foreach (var m in data.Maps["maps"]) if ((string)m["id"] == mapId) map = m;
            rows = map["rows"].ToObject<string[]>();
            width = (int)map["width"];
            height = (int)map["height"];

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.black;
            RenderSettings.fogDensity = 0.06f;
            RenderSettings.ambientLight = new Color(0.05f, 0.05f, 0.06f);

            BuildLevel();
            rig = XRRig.Create(TileCenter(FindTile('S')), Color.black);
            AddFlashlight(XRRig.HeadsetActive ? rig.Right : rig.Head.transform);

            move = XRRig.Input("move", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}", "<Gamepad>/leftStick");
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            turn = XRRig.Input("turn", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}", "<Gamepad>/rightStick");
            turn.AddCompositeBinding("2DVector").With("Left", "<Keyboard>/q").With("Right", "<Keyboard>/e");
            back = XRRig.Input("back", InputActionType.Button, "<XRController>{LeftHand}/menu", "<Keyboard>/escape", "<Gamepad>/start");
        }

        void OnDestroy()
        {
            move?.Dispose();
            turn?.Dispose();
            back?.Dispose();
        }

        void Update()
        {
            if (back.WasPressedThisFrame()) { SceneManager.LoadScene("Menu"); return; }

            // Snap turn 45° around the head.
            var t = turn.ReadValue<Vector2>().x;
            if (turnReady && Mathf.Abs(t) > 0.7f)
            {
                rig.Origin.RotateAroundCameraUsingOriginUp(45f * Mathf.Sign(t));
                turnReady = false;
            }
            else if (Mathf.Abs(t) < 0.3f) turnReady = true;

            // Head-relative movement at the engine's survivor speed, collision on the tile grid.
            var stick = move.ReadValue<Vector2>();
            if (stick.sqrMagnitude < 0.01f) return;
            var head = rig.Head.transform;
            var fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
            var dir = Vector3.ClampMagnitude(fwd * stick.y + right * stick.x, 1f);
            var step = dir * speedTilesPerSec * MetersPerTile * Time.deltaTime;

            var origin = rig.Origin.transform;
            var headOffset = head.position - origin.position;
            var pos = head.position;
            var tryX = pos + new Vector3(step.x, 0, 0);
            if (Free(tryX)) pos = tryX;
            var tryZ = pos + new Vector3(0, 0, step.z);
            if (Free(tryZ)) pos = tryZ;
            origin.position = new Vector3(pos.x - headOffset.x, origin.position.y, pos.z - headOffset.z);
        }

        /** Size of the level in meters (x = map width, y = map height along world Z). */
        public Vector2 WorldSize => new Vector2(width * MetersPerTile, height * MetersPerTile);

        // ---- Tiles ----------------------------------------------------------------------------------

        char At(int x, int y) => x < 0 || y < 0 || x >= width || y >= height ? '#' : rows[y][x];
        static bool Solid(char c) => c == '#' || c == 'C';

        /** Map x → world X, map y → world Z (PROMPT.md 4.3). */
        Vector3 TileCenter(Vector2Int t) => new Vector3((t.x + 0.5f) * MetersPerTile, 0, (t.y + 0.5f) * MetersPerTile);

        Vector2Int FindTile(char c)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (rows[y][x] == c) return new Vector2Int(x, y);
            return new Vector2Int(width / 2, height / 2);
        }

        bool Free(Vector3 world)
        {
            float tx = world.x / MetersPerTile, ty = world.z / MetersPerTile, r = radiusTiles;
            return !Solid(At(Mathf.FloorToInt(tx - r), Mathf.FloorToInt(ty - r))) && !Solid(At(Mathf.FloorToInt(tx + r), Mathf.FloorToInt(ty - r)))
                && !Solid(At(Mathf.FloorToInt(tx - r), Mathf.FloorToInt(ty + r))) && !Solid(At(Mathf.FloorToInt(tx + r), Mathf.FloorToInt(ty + r)));
        }

        // ---- Gray-box level -------------------------------------------------------------------------

        void BuildLevel()
        {
            var root = new GameObject("Level");
            var wall = Mat("Wall"); var floor = Mat("Floor"); var crate = Mat("Crate"); var task = Mat("Task"); var mud = Mat("Mud");
            const float wallH = 3f;

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Floor";
            ground.transform.SetParent(root.transform);
            ground.transform.localScale = new Vector3(width * MetersPerTile, 0.1f, height * MetersPerTile);
            ground.transform.position = new Vector3(width * MetersPerTile / 2, -0.05f, height * MetersPerTile / 2);
            ground.GetComponent<Renderer>().sharedMaterial = floor;

            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var c = rows[y][x];
                    var center = TileCenter(new Vector2Int(x, y));
                    switch (c)
                    {
                        case '#': Block(root, center, new Vector3(1, wallH / MetersPerTile, 1), wallH / 2, wall); break;
                        case 'C': Block(root, center, new Vector3(0.8f, 0.6f, 0.8f), 0.45f, crate); break;
                        case 'T': Block(root, center, new Vector3(0.5f, 0.8f, 0.5f), 0.6f, task); break;
                        case '~': Block(root, center, new Vector3(1, 0.01f, 1), 0.01f, mud); break;
                    }
                }
            StaticBatchingUtility.Combine(root);
        }

        static void Block(GameObject root, Vector3 center, Vector3 sizeTiles, float y, Material m)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(root.transform);
            b.transform.position = new Vector3(center.x, y, center.z);
            b.transform.localScale = sizeTiles * MetersPerTile;
            b.GetComponent<Renderer>().sharedMaterial = m;
        }

        static Material Mat(string name) => Resources.Load<Material>("TestMaterials/" + name);

        static void AddFlashlight(Transform hand)
        {
            var go = new GameObject("Flashlight");
            go.transform.SetParent(hand, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 14f;
            l.spotAngle = 50f;
            l.intensity = 6f;
            l.shadows = LightShadows.Soft;
        }
    }
}
