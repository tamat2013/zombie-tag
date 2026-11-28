// Port of levelInfo in src/logic/progression.ts. The XP table comes from rewards.json.
using Newtonsoft.Json.Linq;

namespace ZombieTag.Logic
{
    public struct LevelInfo
    {
        public int Level;
        public int Into;
        public int Needed;
        public double Progress;
    }

    public static class Progression
    {
        public static LevelInfo Level(JObject rewards, int xp)
        {
            var max = (int)rewards["maxLevel"];
            var next = (JArray)rewards["xpToNext"];
            var level = 1;
            var remaining = xp;
            while (level < max && remaining >= (int)next[level - 1])
            {
                remaining -= (int)next[level - 1];
                level++;
            }
            var needed = level >= max ? 1 : (int)next[level - 1];
            return new LevelInfo { Level = level, Into = remaining, Needed = needed, Progress = level >= max ? 1 : remaining / (double)needed };
        }
    }
}
