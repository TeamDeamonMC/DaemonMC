using DaemonMC.Utils.Text;

namespace DaemonMC.Level
{
    public class WorldManager
    {
        private static readonly object levelsLock = new object();

        public static void LoadWorlds(string worldDirectory)
        {
            if (!Directory.Exists(worldDirectory))
            {
                Log.warn($"{worldDirectory}/ not found. Creating new folder...");
            }
            Directory.CreateDirectory(worldDirectory);

            foreach (string file in Directory.GetFiles(worldDirectory))
            {
                if (Path.GetExtension(file) == ".mcworld")
                {
                    Server.Levels.Add(new World(Path.GetFileNameWithoutExtension(file)));
                }
            }

            if (!Server.Levels.Any(w => w.LevelName == DaemonMC.DefaultWorld))
            {
                Server.Levels.Add(new World(DaemonMC.DefaultWorld));
            }
        }

        public static World? CreateInstance(string templateName, string instanceName)
        {
            lock (levelsLock)
            {
                var levels = Server.Levels;
                if (levels.Any(w => w.LevelName == instanceName))
                {
                    Log.error($"Can't create world instance '{instanceName}': a world with that name already exists");
                    return null;
                }
                var template = levels.FirstOrDefault(w => w.LevelName == templateName);
                if (template == null)
                {
                    Log.error($"Can't create world instance '{instanceName}': template world '{templateName}' is not loaded");
                    return null;
                }

                var instance = template.CreateInstance(instanceName);
                // Copy on write: other threads may be enumerating Server.Levels right now.
                Server.Levels = new List<World>(levels) { instance };
                Log.info($"Created world instance: {instanceName} (copy of {template.SourceName})");
                return instance;
            }
        }

        public static bool UnloadInstance(World world)
        {
            lock (levelsLock)
            {
                world = world.Overworld;
                if (!world.IsInstance || world.IsUnloaded)
                {
                    return false;
                }
                if (world.LoadedDimensions.Any(d => d.OnlinePlayers.Count > 0))
                {
                    Log.warn($"Can't unload world instance '{world.LevelName}': players are still in it");
                    return false;
                }

                Server.Levels = Server.Levels.Where(w => w != world).ToList();
                world.UnloadInstance();
                return true;
            }
        }
    }
}
