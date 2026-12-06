using System.Reflection;
using BepInEx.Bootstrap;
using Common;
using HarmonyLib;
using Service;

namespace ExpandWorldSize;

public class EWD
{
  public const string GUID = "expand_world_data";
  public static bool IsPresent = false;
  // The first version that applies the pole rings (shaders and gameplay) itself, with its own settings.
  private static readonly System.Version PolesVersion = new(1, 85, 1);
  public static bool HandlesPoles = false;
  private static Assembly? Assembly;
  private static MethodInfo? SetSize;
  private static MethodInfo? MethodGetMinimapHeight;
  public static void Apply()
  {
    if (!Chainloader.PluginInfos.TryGetValue(GUID, out var info)) return;
    Assembly = info.Instance.GetType().Assembly;
    HandlesPoles = info.Metadata.Version >= PolesVersion;
    AccessSetSize(Assembly);
    AccessGetMinimapHeight(Assembly);
    Refresh.Forward(Assembly);
    Log.Info("\"Expand World Data\" detected. Applying compatibility.");
    IsPresent = true;
  }
  private static void AccessSetSize(Assembly assembly)
  {
    var type = assembly.GetType("ExpandWorldData.WorldInfo");
    if (type == null) return;
    SetSize = AccessTools.Method(type, "Set");
  }
  private static void AccessGetMinimapHeight(Assembly assembly)
  {
    var type = assembly.GetType("ExpandWorldData.Api");
    if (type == null) return;
    MethodGetMinimapHeight = AccessTools.Method(type, "GetMinimapHeight");
  }

  public static void RefreshSize()
  {
    if (SetSize == null) return;
    SetSize.Invoke(null, [Configuration.WorldRadius, Configuration.WorldTotalRadius, Configuration.WorldStretch, Configuration.BiomeStretch]);
  }
  public static float GetMinimapHeight(float height, Heightmap.Biome biome)
  {
    if (MethodGetMinimapHeight == null) return height;
    return (float)MethodGetMinimapHeight.Invoke(null, [height, biome]);
  }
}
