using System;
using System.IO;
using CritterWars.World;

namespace CritterWars;

internal static class ConfigurationFile
{
    public static string DefaultPath => File.Exists("Config/default.json") ? Path.GetFullPath("Config/default.json")
        : Path.Combine(AppContext.BaseDirectory, "Config", "default.json");
    public static Definitions Load(string? path = null) => Definitions.Parse(File.ReadAllText(path ?? DefaultPath));
}
