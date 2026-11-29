// What makes a map an obstacle course in 3D: the spike traps, the saws on their rails, the checkpoints and the
// finish line. Only the look is here: where they are and what they do comes from the engine.
using System.Collections.Generic;
using UnityEngine;
using ZombieTag.Art;
using ZombieTag.Core;
using Grid = ZombieTag.Core.Grid;

namespace ZombieTag.Run
{
    public sealed class Course
    {
        const float Tile = LevelBuilder.MetersPerTile;
        const float SawHeight = 0.5f;
        const float Spin = 620f; // degrees a second

        readonly ArtLibrary art;
        readonly List<Transform> saws = new List<Transform>();
        readonly Dictionary<Vector2Int, Renderer> checkpoints = new Dictionary<Vector2Int, Renderer>();
        Vector2Int? reached;
        float lastTime = -1;

        /** `still` takes what never moves (it is batched), `moving` what does. */
        public Course(ArtLibrary art, Grid grid, GameMap map, Transform still, Transform moving)
        {
            this.art = art;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var at = new Vector3((x + 0.5f) * Tile, 0, (y + 0.5f) * Tile);
                    var code = grid.TileAt(x, y);
                    if (code == T.HAZARD) art.Spawn("course_spikes", still, at);
                    else if (code == T.CHECKPOINT)
                    {
                        art.Spawn("course_checkpoint", still, at);
                        var glow = art.Spawn("course_checkpoint_glow", moving, at);
                        checkpoints[new Vector2Int(x, y)] = glow.GetComponentInChildren<Renderer>();
                    }
                    else if (code == T.FINISH)
                    {
                        art.Spawn("course_finish_floor", still, at);
                        // The banner stretches along the line the finish tiles make.
                        var alongY = grid.TileAt(x, y - 1) == T.FINISH || grid.TileAt(x, y + 1) == T.FINISH;
                        art.Spawn("course_finish", still, at, alongY ? 90 : 0);
                    }
                }

            double px = grid.R.TILE / (double)Tile;
            foreach (var saw in grid.Saws())
            {
                var z = (float)(saw.Y / px);
                for (var x = (float)(saw.MinX / px); x <= (float)(saw.MaxX / px) + 0.01f; x += Tile)
                    art.Spawn("course_rail", still, new Vector3(x, 0, z));
                saws.Add(art.Spawn("course_saw", moving, new Vector3((float)(saw.OriginX / px), SawHeight, z)).transform);
            }
        }

        /** Moves the saws to where the engine has them (in meters, same order as Grid.Saws) and spins them. */
        public void Tick(IReadOnlyList<Vector3> positions, float time)
        {
            var step = lastTime < 0 ? 0 : time - lastTime;
            lastTime = time;
            for (int i = 0; i < saws.Count; i++)
            {
                if (i < positions.Count) saws[i].position = new Vector3(positions[i].x, SawHeight, positions[i].z);
                // Around the hub: the disc stands in the plane of its rail.
                saws[i].Rotate(0, 0, Spin * step, Space.World);
            }
        }

        /** The checkpoint the player will return to turns green; the one before goes back to red. */
        public void Reach(Vector2Int tile)
        {
            if (reached is Vector2Int old && checkpoints.TryGetValue(old, out var before)) before.sharedMaterial = art.Mat("LedRed");
            if (!checkpoints.TryGetValue(tile, out var now)) return;
            now.sharedMaterial = art.Mat("LedGreen");
            reached = tile;
        }
    }
}
