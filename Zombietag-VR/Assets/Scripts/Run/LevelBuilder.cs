// Builds the 3D level of a map from its tiles: textured walls, floor and ceiling, crates, task consoles, the
// decorations of the map's theme and the ceiling lamps. The furniture is solid too (Grid.AddObstacle).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieTag.Art;
using ZombieTag.Core;
using Grid = ZombieTag.Core.Grid;

namespace ZombieTag.Run
{
    public sealed class LevelBuilder
    {
        public const float MetersPerTile = 1.5f; // presentation only, balance stays in tiles
        public const float WallHeight = 3f;
        const int Chunk = 8;

        sealed class Lamp
        {
            public Light Light;
            public Renderer Tubes;
            public bool Flickers, Broken;
            public float Seed;
        }

        /** What a map is dressed as. */
        sealed class Theme
        {
            public string Wall, Floor, Ceiling, Crate, Console, Litter;
            public Color Lamp;
            // How far what covers the walls stands out of them, in meters.
            public float Relief;
            public bool Mall;
            // What stands along the walls, one model per tile, repeating (null leaves the wall bare).
            public string[] Run;
            // What hangs from the ceiling over open ground.
            public string Hang;
            // Outdoors there is no ceiling, and the lamps stand on posts or hang on walls: "<Lamps>_post" and
            // "<Lamps>_walllamp".
            public string Lamps;
            // Model name and how far its middle stands from the wall (half its depth).
            public (string Model, float Depth)[] Furniture;
        }

        static readonly Theme Hospital = new Theme
        {
            Wall = "Wall", Floor = "Floor", Ceiling = "Ceiling", Crate = "crate", Console = "console", Litter = "debris",
            Lamp = new Color(0.8f, 0.9f, 1f),
            Furniture = new[]
            {
                ("bed", 0.36f), ("bed", 0.36f), ("gurney", 0.31f), ("cabinet", 0.2f), ("cabinet", 0.2f), ("locker", 0.24f),
                ("bench", 0.22f), ("iv_stand", 0.3f), ("bin", 0.24f), ("wheelchair", 0.42f),
            },
        };

        static readonly Theme DeadMall = new Theme
        {
            Wall = "MallWall", Floor = "MallFloor", Ceiling = "MallCeiling", Crate = "mall_stock", Console = "mall_kiosk",
            Litter = "mall_litter", Lamp = new Color(1f, 0.9f, 0.76f), Relief = 0.17f, Mall = true, Hang = "mall_banner",
            Furniture = new[]
            {
                ("mall_cart", 0.33f), ("mall_cart", 0.33f), ("mall_mannequin", 0.24f), ("mall_rack", 0.27f),
                ("mall_rack", 0.27f), ("mall_vending", 0.26f), ("mall_planter", 0.35f), ("mall_bench", 0.28f),
                ("mall_table", 0.31f), ("bin", 0.24f),
            },
        };

        static readonly Theme SecretLab = new Theme
        {
            Wall = "LabWall", Floor = "LabFloor", Ceiling = "LabCeiling", Crate = "lab_stock", Console = "lab_terminal",
            Litter = "lab_litter", Lamp = new Color(0.78f, 0.95f, 1f), Relief = 0.17f, Hang = "lab_hang",
            Run = new[] { "lab_window", "lab_panel", null, "lab_pod", "lab_pod", null, "lab_door", null },
            Furniture = new[]
            {
                ("lab_bench", 0.29f), ("lab_bench", 0.29f), ("lab_server", 0.27f), ("lab_server", 0.27f),
                ("lab_tank", 0.31f), ("lab_barrels", 0.34f), ("lab_trolley", 0.26f), ("bin", 0.24f),
            },
        };

        static readonly Theme Prison = new Theme
        {
            Wall = "PrisonWall", Floor = "PrisonFloor", Ceiling = "PrisonCeiling", Crate = "prison_stock",
            Console = "prison_terminal", Litter = "prison_litter", Lamp = new Color(1f, 0.82f, 0.58f), Relief = 0.18f,
            Hang = "prison_hang",
            Run = new[] { "prison_cell", "prison_cell", "prison_pillar", "prison_cell_open", "prison_cell", null, "prison_door", null },
            Furniture = new[]
            {
                ("prison_bunk", 0.33f), ("prison_bunk", 0.33f), ("prison_table", 0.62f), ("prison_toilet", 0.26f),
                ("prison_weights", 0.51f), ("prison_bench", 0.18f), ("prison_bench", 0.18f), ("bin", 0.24f),
            },
        };

        static readonly Theme School = new Theme
        {
            Wall = "SchoolWall", Floor = "SchoolFloor", Ceiling = "SchoolCeiling", Crate = "school_stock",
            Console = "school_terminal", Litter = "school_litter", Lamp = new Color(1f, 0.94f, 0.74f), Relief = 0.12f,
            Hang = "school_hang",
            Run = new[] { "school_lockers", "school_lockers", null, "school_board", null, "school_door", "school_notice", "school_window" },
            Furniture = new[]
            {
                ("school_desk", 0.5f), ("school_desk", 0.5f), ("school_desk", 0.5f), ("school_shelf", 0.2f),
                ("school_teacher", 0.32f), ("school_cubbies", 0.2f), ("school_cubbies", 0.2f), ("bin", 0.24f),
            },
        };

        static readonly Theme ArmyCamp = new Theme
        {
            Wall = "BaseWall", Floor = "BaseFloor", Crate = "base_stock", Console = "base_terminal",
            Litter = "base_litter", Lamp = new Color(1f, 0.9f, 0.7f), Relief = 0.2f, Lamps = "base",
            Run = new[] { "base_corrugated", "base_sandbag_wall", null, "base_tent", "base_fence", "base_sandbag_wall", null, "base_tent" },
            Furniture = new[]
            {
                ("base_cot", 0.32f), ("base_ammo", 0.23f), ("base_ammo", 0.23f), ("base_jerrycans", 0.17f),
                ("base_rack", 0.19f), ("base_bags", 0.34f), ("base_barrel", 0.28f), ("base_barrel", 0.28f),
            },
        };

        static readonly Theme GhostTown = new Theme
        {
            Wall = "CityWall", Floor = "CityFloor", Crate = "city_stock", Console = "city_terminal",
            Litter = "city_litter", Lamp = new Color(1f, 0.78f, 0.45f), Relief = 0.16f, Lamps = "city",
            Run = new[] { "city_plain", "city_window", "city_door", "city_window", "city_plain", "city_shutter", "city_window", "city_door" },
            Furniture = new[]
            {
                ("city_dumpster", 0.37f), ("city_hydrant", 0.25f), ("city_bench", 0.32f), ("city_barrier", 0.26f),
                ("city_tires", 0.34f), ("city_mailbox", 0.25f), ("bin", 0.24f),
            },
        };

        static readonly Theme Bunker = new Theme
        {
            Wall = "BunkerWall", Floor = "BunkerFloor", Ceiling = "BunkerCeiling", Crate = "bunker_stock",
            Console = "bunker_terminal", Litter = "bunker_litter", Lamp = new Color(0.95f, 0.95f, 0.82f), Relief = 0.19f,
            Hang = "bunker_hang",
            Run = new[] { "bunker_pipes", null, "bunker_blastdoor", "bunker_cabinet", null, "bunker_fan", "bunker_board", null },
            Furniture = new[]
            {
                ("bunker_bunk", 0.31f), ("bunker_generator", 0.3f), ("bunker_shelf", 0.21f), ("bunker_shelf", 0.21f),
                ("bunker_barrels", 0.28f), ("bunker_cylinders", 0.19f), ("bin", 0.24f),
            },
        };

        static readonly Theme NeonArcade = new Theme
        {
            Wall = "ArcadeWall", Floor = "ArcadeFloor", Ceiling = "ArcadeCeiling",
            Crate = "arcade_stock", Console = "arcade_terminal", Litter = "arcade_litter",
            Lamp = new Color(.78f, .6f, 1f), Relief = .28f, Hang = "arcade_hang",
            Run = new[] { "arcade_machines", "arcade_machines", null, "arcade_scores", "arcade_prizes", null, "arcade_machines", null },
            Furniture = new[] { ("arcade_cabinet", .25f), ("arcade_cabinet", .25f), ("arcade_cabinet", .25f), ("arcade_claw", .31f), ("arcade_hockey", .36f), ("arcade_stools", .2f), ("bin", .24f) },
        };

        static readonly Theme LakeCabins = new Theme
        {
            Wall = "CabinsWall", Floor = "CabinsFloor",
            Crate = "cabins_stock", Console = "cabins_terminal", Litter = "cabins_litter",
            Lamp = new Color(1f, .76f, .42f), Relief = .2f, Lamps = "cabins",
            Run = new[] { "cabins_window", null, "cabins_door", "cabins_woodpile", null, "cabins_window", null, "cabins_woodpile" },
            Furniture = new[] { ("cabins_picnic", .52f), ("cabins_canoe", .31f), ("cabins_campfire", .38f), ("cabins_barrels", .26f), ("cabins_stump", .4f), ("bin", .24f) },
        };

        static readonly Theme CreepyMansion = new Theme
        {
            Wall = "MansionWall", Floor = "MansionFloor", Ceiling = "MansionCeiling",
            Crate = "mansion_stock", Console = "mansion_terminal", Litter = "mansion_litter",
            Lamp = new Color(1f, .74f, .45f), Relief = .2f, Hang = "mansion_hang",
            Run = new[] { "mansion_portrait", null, "mansion_window", "mansion_fireplace", null, "mansion_portrait", "mansion_door", null },
            Furniture = new[] { ("mansion_sofa", .3f), ("mansion_clock", .2f), ("mansion_bookcase", .19f), ("mansion_bookcase", .19f), ("mansion_table", .3f), ("mansion_bust", .3f), ("bin", .24f) },
        };

        static readonly Theme GrandHotel = new Theme
        {
            Wall = "HotelWall", Floor = "HotelFloor", Ceiling = "HotelCeiling",
            Crate = "hotel_stock", Console = "hotel_terminal", Litter = "hotel_litter",
            Lamp = new Color(1f, .86f, .62f), Relief = .18f, Hang = "hotel_hang",
            Run = new[] { "hotel_door", null, "hotel_door2", "hotel_painting", "hotel_door", null, "hotel_elevator", null },
            Furniture = new[] { ("hotel_cart", .28f), ("hotel_sofa", .3f), ("hotel_desk", .28f), ("hotel_palm", .34f), ("hotel_palm", .34f), ("bin", .24f) },
        };

        static readonly Theme InfectedFarm = new Theme
        {
            Wall = "FarmWall", Floor = "FarmFloor",
            Crate = "farm_stock", Console = "farm_terminal", Litter = "farm_litter",
            Lamp = new Color(1f, .8f, .5f), Relief = .2f, Lamps = "farm",
            Run = new[] { "farm_barndoor", null, "farm_window", "farm_tools", null, "farm_barndoor", "farm_window", null },
            Furniture = new[] { ("farm_bales", .29f), ("farm_bales", .29f), ("farm_barrow", .25f), ("farm_churns", .24f), ("farm_trough", .25f), ("farm_scarecrow", .25f), ("bin", .24f) },
        };

        static readonly Theme CoalMine = new Theme
        {
            Wall = "MineWall", Floor = "MineFloor", Ceiling = "MineCeiling",
            Crate = "mine_stock", Console = "mine_terminal", Litter = "mine_litter",
            Lamp = new Color(1f, .72f, .38f), Relief = .2f, Hang = "mine_hang",
            Run = new[] { "mine_rubble", "mine_vein", "mine_boarded", "mine_vein", "mine_rubble", null, "mine_vein", null },
            Furniture = new[] { ("mine_cart", .33f), ("mine_tnt", .3f), ("mine_barrels", .26f), ("mine_coal", .16f), ("mine_shelf", .17f), ("bin", .24f) },
        };

        static readonly Theme SwampVillage = new Theme
        {
            Wall = "SwampWall", Floor = "SwampFloor",
            Crate = "swamp_stock", Console = "swamp_terminal", Litter = "swamp_litter",
            Lamp = new Color(.78f, .95f, .5f), Relief = .2f, Lamps = "swamp",
            Run = new[] { "swamp_window", "swamp_reeds", null, "swamp_door", "swamp_reeds", "swamp_window", "swamp_reeds", null },
            Furniture = new[] { ("swamp_boat", .3f), ("swamp_stump", .4f), ("swamp_traps", .24f), ("swamp_barrels", .26f), ("swamp_cauldron", .38f), ("bin", .24f) },
        };

        static readonly Theme OfficeTower = new Theme
        {
            Wall = "OfficeWall", Floor = "OfficeFloor", Ceiling = "OfficeCeiling",
            Crate = "office_stock", Console = "office_terminal", Litter = "office_litter",
            Lamp = new Color(.86f, .92f, 1f), Relief = .14f, Hang = "office_hang",
            Run = new[] { "office_window", "office_window", null, "office_board", "office_window", null, "office_door", null },
            Furniture = new[] { ("office_desk", .3f), ("office_desk", .3f), ("office_cubicle", .31f), ("office_files", .23f), ("office_cooler", .19f), ("office_copier", .31f), ("bin", .24f) },
        };

        static readonly Theme SubwayTunnels = new Theme
        {
            Wall = "SubwayWall", Floor = "SubwayFloor", Ceiling = "SubwayCeiling",
            Crate = "subway_stock", Console = "subway_terminal", Litter = "subway_litter",
            Lamp = new Color(.9f, .96f, .82f), Relief = .12f, Hang = "subway_hang",
            Run = new[] { "subway_name", "subway_ads", null, "subway_map", "subway_train", "subway_train", null, "subway_ads" },
            Furniture = new[] { ("subway_bench", .23f), ("subway_bench", .23f), ("subway_vending", .28f), ("subway_turnstile", .28f), ("subway_trash", .27f), ("bin", .24f) },
        };

        static readonly Theme CruiseShip = new Theme
        {
            Wall = "ShipWall", Floor = "ShipFloor", Ceiling = "ShipCeiling",
            Crate = "ship_stock", Console = "ship_terminal", Litter = "ship_litter",
            Lamp = new Color(1f, .9f, .72f), Relief = .16f, Hang = "ship_hang",
            Run = new[] { "ship_porthole", null, "ship_ring", "ship_porthole", "ship_hatch", null, "ship_porthole", null },
            Furniture = new[] { ("ship_deckchair", .28f), ("ship_deckchair", .28f), ("ship_table", .4f), ("ship_bollards", .2f), ("ship_lockbox", .26f), ("ship_sofa", .3f), ("bin", .24f) },
        };

        static readonly Theme EmptyStadium = new Theme
        {
            Wall = "StadiumWall", Floor = "StadiumFloor",
            Crate = "stadium_stock", Console = "stadium_terminal", Litter = "stadium_litter",
            Lamp = new Color(.92f, .96f, 1f), Relief = .2f, Lamps = "stadium",
            Run = new[] { "stadium_seats", "stadium_seats", "stadium_score", "stadium_seats", "stadium_seats", null, "stadium_gate", null },
            Furniture = new[] { ("stadium_balls", .2f), ("stadium_bench", .17f), ("stadium_goal", .27f), ("stadium_cones", .23f), ("stadium_cooler", .27f), ("bin", .24f) },
        };

        static readonly Theme ToxicFactory = new Theme
        {
            Wall = "FactoryWall", Floor = "FactoryFloor", Ceiling = "FactoryCeiling",
            Crate = "factory_stock", Console = "factory_terminal", Litter = "factory_litter",
            Lamp = new Color(.82f, 1f, .62f), Relief = .2f, Hang = "factory_hang",
            Run = new[] { "factory_pipes", null, "factory_controls", "factory_pipes", "factory_tank", null, "factory_pipes", null },
            Furniture = new[] { ("factory_drums", .28f), ("factory_drums", .28f), ("factory_conveyor", .26f), ("factory_vat", .35f), ("factory_pallets", .27f), ("bin", .24f) },
        };

        static readonly Theme Sewers = new Theme
        {
            Wall = "SewerWall", Floor = "SewerFloor", Ceiling = "SewerCeiling",
            Crate = "sewer_stock", Console = "sewer_terminal", Litter = "sewer_litter",
            Lamp = new Color(.8f, .9f, .6f), Relief = .2f, Hang = "sewer_hang",
            Run = new[] { "sewer_pipes", null, "sewer_outflow", "sewer_ladder", null, "sewer_pipes", "sewer_outflow", null },
            Furniture = new[] { ("sewer_barrels", .26f), ("sewer_pump", .31f), ("sewer_junk", .34f), ("sewer_bed", .25f), ("bin", .24f) },
        };

        static readonly Theme Airport = new Theme
        {
            Wall = "AirportWall", Floor = "AirportFloor", Ceiling = "AirportCeiling",
            Crate = "airport_stock", Console = "airport_terminal", Litter = "airport_litter",
            Lamp = new Color(.84f, .92f, 1f), Relief = .14f, Hang = "airport_hang",
            Run = new[] { "airport_window", "airport_window", null, "airport_board", "airport_window", null, "airport_gate", null },
            Furniture = new[] { ("airport_seats", .28f), ("airport_seats", .28f), ("airport_trolley", .28f), ("airport_scanner", .38f), ("airport_counter", .3f), ("airport_barrier", .17f), ("bin", .24f) },
        };

        static readonly Theme Campus = new Theme
        {
            Wall = "CampusWall", Floor = "CampusFloor", Ceiling = "CampusCeiling",
            Crate = "campus_stock", Console = "campus_terminal", Litter = "campus_litter",
            Lamp = new Color(1f, .92f, .72f), Relief = .14f, Hang = "campus_hang",
            Run = new[] { "campus_notice", null, "campus_window", "campus_board", null, "campus_door", "campus_window", null },
            Furniture = new[] { ("campus_books", .17f), ("campus_books", .17f), ("campus_desk", .3f), ("campus_lectern", .22f), ("campus_chairs", .21f), ("campus_skeleton", .2f), ("bin", .24f) },
        };

        // The obstacle courses have no furniture, crates or task consoles: the route is exactly what the tiles say.
        static readonly Theme TrainingHall = new Theme
        {
            Wall = "RookieWall", Floor = "RookieFloor", Ceiling = "RookieCeiling", Litter = "rookie_litter",
            Lamp = new Color(.95f, .97f, 1f), Relief = .16f, Hang = "rookie_hang",
            Run = new[] { "rookie_pads", "rookie_pads", "rookie_target", "rookie_pads", null, "rookie_pads", "rookie_board", null },
        };

        static readonly Theme TimberYard = new Theme
        {
            Wall = "SawyardWall", Floor = "SawyardFloor", Litter = "sawyard_litter",
            Lamp = new Color(1f, .82f, .52f), Relief = .2f, Lamps = "sawyard",
            Run = new[] { "sawyard_lumber", "sawyard_logs", null, "sawyard_blades", "sawyard_lumber", null, "sawyard_logs", null },
        };

        static readonly Theme SnakeTemple = new Theme
        {
            Wall = "SnakeWall", Floor = "SnakeFloor", Ceiling = "SnakeCeiling", Litter = "snake_litter",
            Lamp = new Color(1f, .74f, .4f), Relief = .2f, Hang = "snake_hang",
            Run = new[] { "snake_carving", null, "snake_vines", "snake_torch", "snake_carving", "snake_vines", null, "snake_torch" },
        };

        static readonly Theme Bog = new Theme
        {
            Wall = "MarshWall", Floor = "MarshFloor", Litter = "marsh_litter",
            Lamp = new Color(.75f, .95f, .62f), Relief = .2f, Lamps = "marsh",
            Run = new[] { "marsh_reeds", "marsh_fence", "marsh_reeds", "marsh_roots", null, "marsh_reeds", "marsh_roots", null },
        };

        static readonly Theme Gauntlet = new Theme
        {
            Wall = "GauntletWall", Floor = "GauntletFloor", Ceiling = "GauntletCeiling", Litter = "gauntlet_litter",
            Lamp = new Color(1f, .62f, .52f), Relief = .22f, Hang = "gauntlet_hang",
            Run = new[] { "gauntlet_blade", null, "gauntlet_spikes", null, "gauntlet_alarm", "gauntlet_blade", null, "gauntlet_spikes" },
        };

        static Theme ThemeOf(string map)
        {
            switch (map)
            {
                case "mall": return DeadMall;
                case "lab": return SecretLab;
                case "prison": return Prison;
                case "school": return School;
                case "base": return ArmyCamp;
                case "city": return GhostTown;
                case "bunker": return Bunker;
                case "arcade": return NeonArcade;
                case "cabins": return LakeCabins;
                case "mansion": return CreepyMansion;
                case "hotel": return GrandHotel;
                case "farm": return InfectedFarm;
                case "mine": return CoalMine;
                case "swamp": return SwampVillage;
                case "office": return OfficeTower;
                case "subway": return SubwayTunnels;
                case "ship": return CruiseShip;
                case "stadium": return EmptyStadium;
                case "factory": return ToxicFactory;
                case "sewer": return Sewers;
                case "airport": return Airport;
                case "campus": return Campus;
                case "obstacle_rookie": return TrainingHall;
                case "obstacle_saw": return TimberYard;
                case "obstacle_snake": return SnakeTemple;
                case "obstacle_marsh": return Bog;
                case "obstacle_gauntlet": return Gauntlet;
                default: return Hospital;
            }
        }

        static readonly string[] Shops = { "fashion", "toys", "cafe", "shoes", "books", "games" };

        public Transform Root;
        public Transform Ceiling;
        readonly Theme theme;
        readonly ArtLibrary art;
        readonly Grid grid;
        readonly GameMap map;
        readonly System.Random rng;
        readonly List<Lamp> lamps = new List<Lamp>();
        readonly Dictionary<int, Renderer> screens = new Dictionary<int, Renderer>();
        Transform props;
        Sludge sludge;
        Course course; // obstacle courses only

        sealed class MeshData
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> Tri = new List<int>();

            /** Corners clockwise as seen from the visible side: bottom-left, top-left, top-right, bottom-right. */
            public void Quad(Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br)
            {
                int i = V.Count;
                V.Add(bl); V.Add(tl); V.Add(tr); V.Add(br);
                Uv.Add(new Vector2(0, 0)); Uv.Add(new Vector2(0, 1)); Uv.Add(new Vector2(1, 1)); Uv.Add(new Vector2(1, 0));
                Tri.Add(i); Tri.Add(i + 1); Tri.Add(i + 2); Tri.Add(i); Tri.Add(i + 2); Tri.Add(i + 3);
            }
        }

        public LevelBuilder(ArtLibrary art, Grid grid, GameMap map)
        {
            this.art = art;
            this.grid = grid;
            this.map = map;
            theme = ThemeOf(map.Id);
            // Seeded by the map name so a map looks the same every time.
            int seed = 17;
            foreach (var c in map.Id) seed = unchecked(seed * 31 + c);
            rng = new System.Random(seed);
        }

        /** Whether the map is outdoors: the night sky instead of a ceiling. */
        public bool OpenSky => theme.Lamps != null;

        /** Engine position (px) to world position: map x → world X, map y → world Z. */
        public Vector3 World(double x, double y, float height = 0) =>
            new Vector3((float)(x / grid.R.TILE) * MetersPerTile, height, (float)(y / grid.R.TILE) * MetersPerTile);

        public Vector2 WorldSize => new Vector2(map.Width * MetersPerTile, map.Height * MetersPerTile);

        Vector3 Center(int tx, int ty, float height = 0) =>
            new Vector3((tx + 0.5f) * MetersPerTile, height, (ty + 0.5f) * MetersPerTile);

        bool Wall(int tx, int ty) => grid.TileAt(tx, ty) == T.WALL;

        /** Whether a point on the floor is inside something that blocks movement. */
        public bool Solid(Vector3 p) =>
            Grid.IsSolid(grid.TileAt(Mathf.FloorToInt(p.x / MetersPerTile), Mathf.FloorToInt(p.z / MetersPerTile)));

        // ---- Sound against the level ----------------------------------------------------------------

        /** What stops a sound: walls, floor, ceiling, and the crates and consoles as high and wide as they look. */
        bool Muffles(Vector3 p)
        {
            if (p.y < 0.02f || p.y > WallHeight - 0.02f) return true;
            int tx = Mathf.FloorToInt(p.x / MetersPerTile), ty = Mathf.FloorToInt(p.z / MetersPerTile);
            var tile = grid.TileAt(tx, ty);
            if (tile == T.WALL) return true;
            var relief = theme.Relief;
            if (relief > 0 && (Wall(Tile(p.x - relief), ty) || Wall(Tile(p.x + relief), ty)
                || Wall(tx, Tile(p.z - relief)) || Wall(tx, Tile(p.z + relief)))) return true;
            if (tile != T.CRATE && tile != T.TASK) return false;
            float half = tile == T.CRATE ? 0.65f : 0.42f, high = tile == T.CRATE ? 1.35f : 1.55f;
            var middle = Center(tx, ty);
            return p.y < high && Mathf.Abs(p.x - middle.x) < half && Mathf.Abs(p.z - middle.z) < half;
        }

        static int Tile(float meters) => Mathf.FloorToInt(meters / MetersPerTile);

        /** How far a sound travels from `from` toward `direction` before something stops it, up to `max` meters. */
        public float SoundReach(Vector3 from, Vector3 direction, float max)
        {
            const float step = 0.12f;
            float clear = 0;
            while (clear < max)
            {
                var next = Mathf.Min(clear + step, max);
                if (Muffles(from + direction * next))
                {
                    for (int i = 0; i < 4; i++) // close in on the surface
                    {
                        var middle = (clear + next) / 2;
                        if (Muffles(from + direction * middle)) next = middle; else clear = middle;
                    }
                    return Mathf.Max(0, clear - 0.015f); // just short of it, so the surface does not hide the wave
                }
                clear = next;
            }
            return max;
        }

        /**
         * The first wall between a viewer and a sound: the point on the viewer's side of it, and the way that side
         * faces. The point is kept far enough from the wall's end for a mark around it to lie on the wall.
         */
        public bool WallBetween(Vector3 viewer, Vector3 source, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero;
            var way = source - viewer;
            way.y = 0;
            var length = way.magnitude;
            if (length < 0.01f) return false;
            way /= length;
            int tx = Mathf.FloorToInt(viewer.x / MetersPerTile), ty = Mathf.FloorToInt(viewer.z / MetersPerTile);
            int sx = way.x > 0 ? 1 : -1, sy = way.z > 0 ? 1 : -1;
            // Distance along the way between two tile borders, and to the next one.
            bool alongX = Mathf.Abs(way.x) > 1e-5f, alongY = Mathf.Abs(way.z) > 1e-5f;
            float dx = alongX ? MetersPerTile / Mathf.Abs(way.x) : float.MaxValue;
            float dy = alongY ? MetersPerTile / Mathf.Abs(way.z) : float.MaxValue;
            float nx = alongX ? ((tx + (sx > 0 ? 1 : 0)) * MetersPerTile - viewer.x) / way.x : float.MaxValue;
            float ny = alongY ? ((ty + (sy > 0 ? 1 : 0)) * MetersPerTile - viewer.z) / way.z : float.MaxValue;
            while (Mathf.Min(nx, ny) < length)
            {
                bool acrossX = nx < ny;
                var travelled = acrossX ? nx : ny;
                if (acrossX) { tx += sx; nx += dx; }
                else { ty += sy; ny += dy; }
                if (!Wall(tx, ty)) continue;

                normal = acrossX ? new Vector3(-sx, 0, 0) : new Vector3(0, 0, -sy);
                point = viewer + way * travelled + normal * theme.Relief; // in front of what covers the wall
                point.y = 1.35f;
                // Where the wall does not go on to the side, pull the point in from its end.
                const float margin = 0.62f;
                if (acrossX)
                {
                    float low = ty * MetersPerTile, high = low + MetersPerTile;
                    if (!Wall(tx, ty - 1) || Wall(tx - sx, ty - 1)) point.z = Mathf.Max(point.z, low + margin);
                    if (!Wall(tx, ty + 1) || Wall(tx - sx, ty + 1)) point.z = Mathf.Min(point.z, high - margin);
                }
                else
                {
                    float low = tx * MetersPerTile, high = low + MetersPerTile;
                    if (!Wall(tx - 1, ty) || Wall(tx - 1, ty - sy)) point.x = Mathf.Max(point.x, low + margin);
                    if (!Wall(tx + 1, ty) || Wall(tx + 1, ty - sy)) point.x = Mathf.Min(point.x, high - margin);
                }
                return true;
            }
            return false;
        }

        /** Whether a point is in the slow spill. */
        public bool Wading(Vector3 p) => sludge.Covers(p);

        public void Splash(Vector3 feet) => sludge.Splash(feet);

        public void Build()
        {
            Root = new GameObject("Level").transform;
            props = new GameObject("Props").transform;
            props.SetParent(Root, false);
            Ceiling = new GameObject("Ceiling").transform;
            Ceiling.SetParent(Root, false);

            Surfaces();
            Objects();
            sludge = new Sludge(art, grid, map, Root, props);
            Decorations();
            if (theme.Mall) ShopFronts();
            else if (theme.Run != null) WallRun();
            else WallDamage();
            if (theme.Hang != null) Hanging();
            Lamps();
            if (map.Kind == "obstacle") course = new Course(art, grid, map, props, Root);
            StaticBatchingUtility.Combine(props.gameObject);
        }

        // ---- Walls, floor, ceiling ------------------------------------------------------------------

        void Surfaces()
        {
            const float s = MetersPerTile, h = WallHeight;
            for (int cy = 0; cy < map.Height; cy += Chunk)
                for (int cx = 0; cx < map.Width; cx += Chunk)
                {
                    MeshData walls = new MeshData(), floor = new MeshData(), ceiling = new MeshData();
                    for (int y = cy; y < Mathf.Min(cy + Chunk, map.Height); y++)
                        for (int x = cx; x < Mathf.Min(cx + Chunk, map.Width); x++)
                        {
                            if (Wall(x, y)) continue;
                            float x0 = x * s, x1 = x0 + s, z0 = y * s, z1 = z0 + s;
                            floor.Quad(new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, 0, z0));
                            if (!OpenSky) ceiling.Quad(new Vector3(x0, h, z1), new Vector3(x0, h, z0), new Vector3(x1, h, z0), new Vector3(x1, h, z1));
                            if (Wall(x, y + 1)) walls.Quad(new Vector3(x0, 0, z1), new Vector3(x0, h, z1), new Vector3(x1, h, z1), new Vector3(x1, 0, z1));
                            if (Wall(x, y - 1)) walls.Quad(new Vector3(x1, 0, z0), new Vector3(x1, h, z0), new Vector3(x0, h, z0), new Vector3(x0, 0, z0));
                            if (Wall(x + 1, y)) walls.Quad(new Vector3(x1, 0, z1), new Vector3(x1, h, z1), new Vector3(x1, h, z0), new Vector3(x1, 0, z0));
                            if (Wall(x - 1, y)) walls.Quad(new Vector3(x0, 0, z0), new Vector3(x0, h, z0), new Vector3(x0, h, z1), new Vector3(x0, 0, z1));
                        }
                    MeshObject("Walls", walls, theme.Wall, Root);
                    MeshObject("Floor", floor, theme.Floor, Root);
                    MeshObject("Ceiling", ceiling, theme.Ceiling, Ceiling);
                }
        }

        void MeshObject(string name, MeshData d, string material, Transform parent)
        {
            if (d.V.Count == 0) return;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(d.V);
            mesh.SetUVs(0, d.Uv);
            mesh.SetTriangles(d.Tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = art.Mat(material);
            r.shadowCastingMode = ShadowCastingMode.TwoSided;
        }

        // ---- Things on tiles -------------------------------------------------------------------------

        void Objects()
        {
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var code = grid.TileAt(x, y);
                    if (code == T.CRATE) art.Spawn(theme.Crate, props, Center(x, y), 90 * rng.Next(4));
                }

            foreach (var station in grid.TaskStations())
            {
                var yaw = OpenSideYaw(station.Tx, station.Ty);
                var pos = Center(station.Tx, station.Ty);
                art.Spawn(theme.Console, props, pos, yaw);
                var screen = art.Spawn("console_screen", Root, pos, yaw);
                var r = screen.GetComponentInChildren<Renderer>();
                if (r != null) screens[station.Index] = r;
                var glow = new GameObject("Screen Glow").AddComponent<Light>();
                glow.transform.SetParent(screen.transform, false);
                glow.transform.localPosition = new Vector3(0, 1.4f, 0.5f);
                glow.type = LightType.Point;
                glow.color = new Color(0.3f, 1f, 0.5f);
                glow.range = 3f;
                glow.intensity = 1.2f;
            }
        }

        /** Direction (yaw) a station faces: toward an open neighbour, preferring one with a wall behind it. */
        float OpenSideYaw(int tx, int ty)
        {
            var dirs = new[] { (0, -1, 180f), (0, 1, 0f), (-1, 0, 270f), (1, 0, 90f) };
            foreach (var (dx, dy, yaw) in dirs)
                if (!Grid.IsSolid(grid.TileAt(tx + dx, ty + dy)) && Wall(tx - dx, ty - dy)) return yaw;
            foreach (var (dx, dy, yaw) in dirs)
                if (!Grid.IsSolid(grid.TileAt(tx + dx, ty + dy))) return yaw;
            return 0;
        }

        void Flat(string name, Vector3 position, float size, float yaw, string material)
        {
            var d = new MeshData();
            float h = size / 2;
            d.Quad(new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h));
            var before = props.childCount;
            MeshObject(name, d, material, props);
            var t = props.GetChild(before);
            t.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- Decorations -----------------------------------------------------------------------------

        void Decorations()
        {
            var keepClear = new HashSet<(int, int)>();
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var code = grid.TileAt(x, y);
                    if (code == T.TASK || code == T.SURVIVOR_SPAWN || code == T.ZOMBIE_SPAWN)
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++) keepClear.Add((x + dx, y + dy));
                }

            var sides = new[] { (0, -1), (0, 1), (-1, 0), (1, 0) };
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (grid.TileAt(x, y) != T.FLOOR) continue;
                    // Doorways and narrow passages stay empty.
                    bool narrow = (Wall(x - 1, y) && Wall(x + 1, y)) || (Wall(x, y - 1) && Wall(x, y + 1));
                    var walls = new List<(int, int)>();
                    foreach (var (dx, dy) in sides) if (Wall(x + dx, y + dy)) walls.Add((dx, dy));

                    if (walls.Count > 0)
                    {
                        var (dx, dy) = walls[rng.Next(walls.Count)];
                        var away = new Vector3(-dx, 0, -dy);
                        var onWall = Center(x, y) - away * (MetersPerTile / 2);
                        var yaw = Quaternion.LookRotation(away).eulerAngles.y;
                        if (theme.Furniture != null && !narrow && !keepClear.Contains((x, y)) && rng.NextDouble() < 0.28)
                        {
                            var (model, depth) = theme.Furniture[rng.Next(theme.Furniture.Length)];
                            Block(art.Spawn(model, props, onWall + away * (depth + theme.Relief), yaw));
                        }
                        if (theme == Hospital && ((dy != 0 ? y % 7 == 1 || y % 7 == 5 : x % 7 == 1) || rng.NextDouble() < 0.12))
                            art.Spawn("pipes", props, onWall, yaw);
                    }

                    if (rng.NextDouble() < 0.045) art.Spawn(theme.Litter, props, Center(x, y), rng.Next(360));
                    if (theme.Furniture != null && rng.NextDouble() < 0.05) // no blood on a course
                    {
                        var jitter = new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f);
                        Flat("Blood", Center(x, y, 0.006f + (float)rng.NextDouble() * 0.003f) + jitter,
                            0.7f + (float)rng.NextDouble() * 1.3f, rng.Next(360), "Blood" + rng.Next(3));
                    }
                }
        }

        /** Furniture takes up the room it looks like it takes; what is low enough can be jumped over. */
        void Block(GameObject piece)
        {
            var renderers = piece.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var box = renderers[0].bounds;
            foreach (var r in renderers) box.Encapsulate(r.bounds);
            double px = grid.R.TILE / MetersPerTile;
            grid.AddObstacle(new Obstacle
            {
                MinX = box.min.x * px, MinY = box.min.z * px, MaxX = box.max.x * px, MaxY = box.max.z * px,
                Low = box.max.y <= grid.R.JUMP_MAX_HEIGHT_M,
            });
        }

        /** Cracks, fallen plaster, peeling paint and smashed tiles: small real shapes on the walls. */
        void WallDamage()
        {
            // Its own random numbers, so adding damage does not move the furniture.
            var r = new System.Random(map.Id.Length * 7919 + map.Width * 31 + map.Height);
            float Range(float from, float to) => from + (float)r.NextDouble() * (to - from);
            var sides = new[] { (0, -1), (0, 1), (-1, 0), (1, 0) };
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (Wall(x, y)) continue;
                    foreach (var (dx, dy) in sides)
                    {
                        if (!Wall(x + dx, y + dy)) continue;
                        var away = new Vector3(-dx, 0, -dy);
                        var along = new Vector3(dy, 0, -dx);
                        var onWall = Center(x, y) - away * (MetersPerTile / 2 - 0.001f);
                        var yaw = Quaternion.LookRotation(away).eulerAngles.y;

                        // The plaster is the upper half, below the pipes.
                        var roll = r.NextDouble();
                        var model = roll < 0.16 ? "crack_" + "abc"[r.Next(3)] : roll < 0.19 ? "wall_hole"
                            : roll < 0.26 ? "paint_flakes" : null;
                        if (model != null)
                            art.Spawn(model, props, onWall + along * Range(-0.4f, 0.4f) + Vector3.up * Range(1.98f, 2.05f), yaw);

                        // Smashed tiles sit exactly on the painted tile grid: 6 across, one every 12.5 cm up.
                        if (r.NextDouble() < 0.12)
                            art.Spawn("tile_broken", props, onWall + along * ((r.Next(6) + 0.5f) * 0.25f - 0.75f)
                                + Vector3.up * ((r.Next(2, 11) + 0.5f) * 0.125f), yaw);
                    }
                }
        }

        // ---- The mall --------------------------------------------------------------------------------

        /** Every wall is a row of shops: a column, two display windows and a shutter, with the shop's name. */
        void ShopFronts()
        {
            var sides = new[] { (0, -1), (0, 1), (-1, 0), (1, 0) };
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (Wall(x, y)) continue;
                    foreach (var (dx, dy) in sides)
                    {
                        if (!Wall(x + dx, y + dy)) continue;
                        var away = new Vector3(-dx, 0, -dy);
                        var onWall = Center(x, y) - away * (MetersPerTile / 2);
                        var yaw = Quaternion.LookRotation(away).eulerAngles.y;
                        // Counted along the wall, so neighbouring tiles make one shop.
                        int along = dy != 0 ? x : y, line = dy != 0 ? y : x;
                        var part = along % 4;
                        // Which window: whole shops differ from their neighbours, and now and then one is boarded up.
                        var shop = along / 4 + line * 2 + dx + 1;
                        var window = (shop * 3 + part) % 5 == 0 ? "mall_window_boards"
                            : (shop + part) % 2 == 0 ? "mall_window" : "mall_window_b";
                        art.Spawn(part == 0 ? "mall_pillar" : part == 3 ? "mall_shutter" : window, props, onWall, yaw);
                        if (part == 1 || part == 3 && (along / 4 + line) % 3 == 0)
                            art.Spawn("mall_sign_" + Shops[(along / 4 * 5 + line * 3 + dx + dy + 2) % Shops.Length],
                                props, onWall, yaw);
                    }
                }
        }

        // ---- The other themes ------------------------------------------------------------------------

        /** The theme's wall pieces, one per tile, in the order they repeat along a wall. */
        void WallRun()
        {
            var sides = new[] { (0, -1), (0, 1), (-1, 0), (1, 0) };
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (Wall(x, y)) continue;
                    foreach (var (dx, dy) in sides)
                    {
                        if (!Wall(x + dx, y + dy)) continue;
                        var away = new Vector3(-dx, 0, -dy);
                        var onWall = Center(x, y) - away * (MetersPerTile / 2);
                        int along = dy != 0 ? x : y, line = dy != 0 ? y : x;
                        // Each wall starts somewhere else in the order. (+8 keeps the number positive.)
                        var model = theme.Run[(along + line * 3 + dx * 2 + dy + 8) % theme.Run.Length];
                        if (model != null) art.Spawn(model, props, onWall, Quaternion.LookRotation(away).eulerAngles.y);
                    }
                }
        }

        /** Banners, signs or ducts over the open halls, between the lamps. */
        void Hanging()
        {
            for (int y = 2; y < map.Height - 2; y++)
                for (int x = 2; x < map.Width - 2; x++)
                {
                    if (x % 6 != 1 || y % 7 != 5 || x % 5 == 3 && y % 5 == 3) continue;
                    var open = true;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++) open &= !Wall(x + dx, y + dy);
                    if (open) art.Spawn(theme.Hang, props, Center(x, y, WallHeight), (x + y) % 2 * 90);
                }
        }

        // ---- Lamps -----------------------------------------------------------------------------------

        void Lamps()
        {
            var holder = new GameObject("Lamps").transform;
            holder.SetParent(Root, false);
            if (OpenSky) Moonlight(holder);
            for (int y = 1; y < map.Height - 1; y++)
                for (int x = 1; x < map.Width - 1; x++)
                {
                    if (x % 5 != 3 || y % 5 != 3 || Wall(x, y)) continue;
                    GameObject body, tubes;
                    Vector3 shine; // where the light comes from, seen from the body
                    if (!OpenSky)
                    {
                        var pos = Center(x, y, WallHeight);
                        body = art.Spawn("lamp_body", holder, pos);
                        tubes = art.Spawn("lamp_tubes", body.transform, pos);
                        shine = new Vector3(0, -0.4f, 0);
                    }
                    else if (!OutdoorLamp(holder, x, y, out body, out tubes, out shine)) continue;
                    var roll = rng.NextDouble();
                    var lamp = new Lamp
                    {
                        Tubes = tubes.GetComponentInChildren<Renderer>(),
                        Broken = roll < 0.22,
                        Flickers = roll >= 0.22 && roll < 0.45,
                        Seed = (float)rng.NextDouble() * 100,
                    };
                    if (lamp.Broken) { if (lamp.Tubes != null) lamp.Tubes.sharedMaterial = art.Mat("LightOff"); }
                    else
                    {
                        var l = new GameObject("Light").AddComponent<Light>();
                        l.transform.SetParent(body.transform, false);
                        l.transform.position = body.transform.position + shine;
                        l.type = LightType.Point;
                        l.color = theme.Lamp;
                        l.range = OpenSky ? 11f : 7.5f; // the posts and wall lamps hang higher over wider ground
                        l.intensity = OpenSky ? 8f : 4.5f;
                        l.shadows = LightShadows.None;
                        lamp.Light = l;
                    }
                    lamps.Add(lamp);
                }
        }

        /** A faint cold light from above, so what the lamps do not reach is not black. */
        static void Moonlight(Transform holder)
        {
            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.transform.SetParent(holder, false);
            moon.transform.rotation = Quaternion.Euler(55, 205, 0);
            moon.type = LightType.Directional;
            moon.color = new Color(0.66f, 0.72f, 0.88f);
            moon.intensity = 0.5f;
            moon.shadows = LightShadows.None;
        }

        /**
         * A post in the middle of open ground (where it cannot close a way), else a lamp on a wall beside the tile.
         * Nothing where there is neither.
         */
        bool OutdoorLamp(Transform holder, int x, int y, out GameObject body, out GameObject tubes, out Vector3 shine)
        {
            body = tubes = null;
            shine = Vector3.zero;
            var open = true;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++) open &= grid.TileAt(x + dx, y + dy) == T.FLOOR;
            if (open)
            {
                var foot = Center(x, y);
                body = art.Spawn(theme.Lamps + "_post", holder, foot);
                tubes = art.Spawn(theme.Lamps + "_post_tubes", body.transform, foot);
                shine = body.transform.forward * 0.52f + Vector3.up * 3.3f;
                double px = grid.R.TILE / MetersPerTile;
                grid.AddPost(new Obstacle
                {
                    MinX = (foot.x - 0.13f) * px, MinY = (foot.z - 0.13f) * px,
                    MaxX = (foot.x + 0.13f) * px, MaxY = (foot.z + 0.13f) * px,
                }, x, y);
                return true;
            }
            foreach (var (dx, dy) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
            {
                if (!Wall(x + dx, y + dy)) continue;
                var away = new Vector3(-dx, 0, -dy);
                var onWall = Center(x, y) - away * (MetersPerTile / 2);
                var yaw = Quaternion.LookRotation(away).eulerAngles.y;
                body = art.Spawn(theme.Lamps + "_walllamp", holder, onWall, yaw);
                tubes = art.Spawn(theme.Lamps + "_walllamp_tubes", body.transform, onWall, yaw);
                shine = away * 0.4f + Vector3.up * 2.65f;
                return true;
            }
            return false;
        }

        /** Zombie eyes see an even light: the lamps glare less (their glow in the air does the rest). */
        public bool SoftLight { get; set; }

        /** The saws, where the engine has them this frame. */
        public void MoveSaws(IReadOnlyList<Vec> positions, float time) =>
            course?.Tick(positions.Select(p => World(p.X, p.Y)).ToList(), time);

        /** The player will now return to the checkpoint at this engine position. */
        public void ReachCheckpoint(Vec at) => course?.Reach(new Vector2Int(grid.ToTile(at.X), grid.ToTile(at.Y)));

        /** Flickering, and only the lamps near the player stay lit (the fog hides the rest anyway). */
        public void Tick(Vector3 viewer, float time)
        {
            sludge.Tick(viewer, time);
            foreach (var lamp in lamps)
            {
                if (lamp.Light == null) continue;
                var near = (lamp.Light.transform.position - viewer).sqrMagnitude < 18f * 18f;
                var on = true;
                if (lamp.Flickers)
                {
                    var n = Mathf.PerlinNoise(lamp.Seed, time * 7f);
                    on = n > 0.42f;
                    if (lamp.Tubes != null) lamp.Tubes.sharedMaterial = art.Mat(on ? "Light" : "LightOff");
                }
                lamp.Light.enabled = near && on;
                lamp.Light.intensity = (SoftLight ? 2.2f : 4.5f) * (OpenSky ? 1.8f : 1f);
            }
        }

        /** Dims the screen of a task the local player has finished. */
        public void SetDone(int station)
        {
            if (screens.TryGetValue(station, out var r)) r.sharedMaterial = art.Mat("ScreenDone");
        }
    }
}
