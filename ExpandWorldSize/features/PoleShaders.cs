using Common;
using HarmonyLib;
using SoftReferenceableAssets;

namespace ExpandWorldSize;

public static class PoleShaders
{
  // The ring numbers of the shaders are real meters, so they follow the radius.
  public static void Update(bool menu, bool bc)
  {
    var enabled = !menu && !bc && !EWD.HandlesPoles && Configuration.FixPoleShaders;
    var rings = enabled ? Patcher.Rings : null;
    PoleShaderSwap.Configure(rings, Configuration.FixPoleShadersWater, EWS.VERSION);
    Patches.Apply(Patcher.Harmony, rings != null, typeof(Heightmap), nameof(Heightmap.Initialize), typeof(PoleShaders), nameof(SwapHeightmapMaterial), HarmonyPatchType.Prefix);
    Patches.Apply(Patcher.Harmony, rings != null, typeof(ZNetScene), nameof(ZNetScene.Awake), typeof(PoleShaders), nameof(Rescan), HarmonyPatchType.Postfix);
    Patches.Apply(Patcher.Harmony, rings != null, typeof(AssetLoader), "InvokeCallbacks", typeof(PoleShaders), nameof(Rescan), HarmonyPatchType.Postfix);
  }

  private static void Rescan() => PoleShaderSwap.Rescan();

  // The terrain material is copied when a heightmap initializes, so the shared material must be swapped first.
  private static void SwapHeightmapMaterial(Heightmap __instance) => PoleShaderSwap.Swap(__instance.m_material);
}
