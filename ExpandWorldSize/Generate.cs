using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using Service;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace ExpandWorldSize;

[HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.Pregenerate)), HarmonyPriority(Priority.HigherThanNormal)]
public class Pregenerate
{
  static void Prefix(WorldGenerator __instance)
  {
    // River points must at least be cleaned.
    // But better clean up everything.
    __instance.m_riverCacheLock.EnterWriteLock();
    __instance.m_riverPoints = [];
    __instance.m_rivers = [];
    __instance.m_streams = [];
    __instance.m_lakes = [];
    __instance.m_cachedRiverGrid = new(-999999, -999999);
    __instance.m_cachedRiverPoints = [];
    __instance.m_riverCacheLock.ExitWriteLock();
  }
}

// Cache might have wrong map size so has to be fully reimplemented.
// This could be transpiled too but more complex.
[HarmonyPatch(typeof(Minimap), nameof(Minimap.TryLoadMinimapTextureData))]
public class PatchTryLoadMinimapTextureData
{
  static bool Prefix(Minimap __instance, ref bool __result)
  {
    __result = TryLoadMinimapTextureData(__instance);
    return false;
  }

  private static bool TryLoadMinimapTextureData(Minimap obj)
  {
    if (string.IsNullOrEmpty(obj.m_cachedMinimapMaskTexturePath) || !File.Exists(obj.m_cachedMinimapMaskTexturePath))
      return false;
    if (string.IsNullOrEmpty(obj.m_cachedMinimapBiomeTexturePath) || !File.Exists(obj.m_cachedMinimapBiomeTexturePath))
      return false;
    if (string.IsNullOrEmpty(obj.m_cachedMinimapHeightTexturePath) || !File.Exists(obj.m_cachedMinimapHeightTexturePath))
      return false;
    if (string.IsNullOrEmpty(obj.m_cachedMinimapMetaPath) || !File.Exists(obj.m_cachedMinimapMetaPath))
      return false;
    if (ZNet.World.m_worldVersion != Version.World.DeepNorth)
      return false;

    try
    {
      var value = File.ReadAllBytes(obj.m_cachedMinimapMetaPath);
      if (BitConverter.ToInt32(value, 0) != ZNet.World.m_seed)
      {
        ZLog.LogWarning("Regenerating minimap: Minimap seed is wrong.");
        return false;
      }
      var cachedMinimap = (Version.CachedMinimap)BitConverter.ToInt32(value, 4);
      if (cachedMinimap != Version.CachedMinimap.Original)
      {
        ZLog.Log($"Regenerating minimap: Minimap version changed from: {cachedMinimap} to {Version.CachedMinimap.Original}.");
        return false;
      }
    }
    catch (Exception)
    {
      return false;
    }

    Stopwatch stopwatch = Stopwatch.StartNew();
    try
    {
      var maskBytes = File.ReadAllBytes(obj.m_cachedMinimapMaskTexturePath);
      var biomeBytes = File.ReadAllBytes(obj.m_cachedMinimapBiomeTexturePath);
      var heightBytes = File.ReadAllBytes(obj.m_cachedMinimapHeightTexturePath);

      var maskColors = Utils.CompressedBufferToColors(maskBytes);
      var biomeColors = Utils.CompressedBufferToColors(biomeBytes);
      var heightColors = Utils.CompressedHalfBufferToRedChannel(heightBytes);

      var expectedLength = obj.m_textureSize * obj.m_textureSize;
      if (maskColors.Length != expectedLength || biomeColors.Length != expectedLength || heightColors.Length != expectedLength)
      {
        ZLog.LogWarning($"Regenerating minimap: Minimap texture size mismatch. Expected length: {expectedLength}, but got maskColors: {maskColors.Length}, biomeColors: {biomeColors.Length}, heightColors: {heightColors.Length}");
        return false;
      }

      obj.m_forestMaskTexture.SetPixels32(maskColors);
      obj.m_forestMaskTexture.Apply();
      obj.m_mapTexture.SetPixels32(biomeColors);
      obj.m_mapTexture.Apply();
      obj.m_heightTexture.SetPixels(heightColors);
      obj.m_heightTexture.Apply();
    }
    catch (Exception ex)
    {
      ZLog.LogWarning("Regenerating minimap: Error loading minimap files: " + ex.Message + " Stacktrace: " + ex.StackTrace);
      return false;
    }
    ZLog.Log("Loading minimap textures done [" + stopwatch.ElapsedMilliseconds.ToString() + "ms]");
    return true;
  }
}

[HarmonyPatch(typeof(Minimap), nameof(Minimap.GenerateWorldMap))]
public class MapGeneration
{
  // Some map mods may do stuff after generation which won't work with async.
  // So do one "fake" generate call to trigger those.
  static bool DoFakeGenerate = false;
  static bool Prefix(Minimap __instance)
  {
    if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return true;
    if (DoFakeGenerate)
    {
      DoFakeGenerate = false;
      return false;
    }
    // BC and LPA both include multi-threaded map generation.
    if (BetterContinents.IsEnabled())
    {
      Log.Info($"Better Continents enabled, skipping map generation.");
      return true;
    }
    if (LPACompatibility.IsEnabled())
    {
      Log.Info($"Location Placement Accelerator detected, skipping map generation.");
      return true;
    }
    Game.instance.StartCoroutine(Coroutine(__instance));
    return false;
  }
  public static void Cancel()
  {
    if (CTS != null)
    {
      Log.Info($"Cancelling previous map generation.");
      CTS.Cancel();
      CTS = null;
    }
  }
  public static void UpdateTextureSize(Minimap map, int textureSize)
  {
    if (map.m_textureSize == textureSize) return;
    map.m_textureSize = textureSize;
    // Before Minimap.Start, vanilla creates the textures and material instances itself.
    if (map.m_mapTexture == null) return;
    UnityEngine.Object.Destroy(map.m_mapTexture);
    UnityEngine.Object.Destroy(map.m_forestMaskTexture);
    UnityEngine.Object.Destroy(map.m_heightTexture);
    UnityEngine.Object.Destroy(map.m_fogTexture);
    map.m_mapTexture = new(map.m_textureSize, map.m_textureSize, TextureFormat.RGB24, false)
    {
      name = "_Minimap m_mapTexture",
      wrapMode = TextureWrapMode.Clamp
    };
    map.m_forestMaskTexture = map.CreateMapTexture([GraphicsFormat.B4G4R4A4_UNormPack16, GraphicsFormat.R4G4B4A4_UNormPack16], TextureFormat.RGBA32);
    map.m_forestMaskTexture.name = "_Minimap m_forestMaskTexture";
    map.m_forestMaskTexture.wrapMode = TextureWrapMode.Clamp;
    map.m_heightTexture = new(map.m_textureSize, map.m_textureSize, TextureFormat.RHalf, false, true)
    {
      name = "_Minimap m_heightTexture",
      wrapMode = TextureWrapMode.Clamp
    };
    map.m_fogTexture = map.CreateMapTexture([GraphicsFormat.R8G8_UNorm], TextureFormat.RGBA32);
    map.m_fogTexture.name = "_Minimap m_fogTexture";
    map.m_fogTexture.wrapMode = TextureWrapMode.Clamp;
    map.m_explored = new BitArray(map.m_textureSize * map.m_textureSize, false);
    map.m_exploredOthers = new BitArray(map.m_textureSize * map.m_textureSize, false);
    map.m_mapLargeShader.SetTexture("_MainTex", map.m_mapTexture);
    map.m_mapLargeShader.SetTexture("_MaskTex", map.m_forestMaskTexture);
    map.m_mapLargeShader.SetTexture("_HeightTex", map.m_heightTexture);
    map.m_mapLargeShader.SetTexture("_FogTex", map.m_fogTexture);
    map.m_mapSmallShader.SetTexture("_MainTex", map.m_mapTexture);
    map.m_mapSmallShader.SetTexture("_MaskTex", map.m_forestMaskTexture);
    map.m_mapSmallShader.SetTexture("_HeightTex", map.m_heightTexture);
    map.m_mapSmallShader.SetTexture("_FogTex", map.m_fogTexture);
    map.Reset();
  }
  public static bool Generating => CTS != null;
  static CancellationTokenSource? CTS = null;
  static IEnumerator Coroutine(Minimap map)
  {
    Cancel();

    Log.Info($"Starting minimap generation.");
    Stopwatch stopwatch = Stopwatch.StartNew();
    Minimap.DeleteMapTextureData(ZNet.World.m_name);

    var restart = false;
    CancellationTokenSource cts = new();
    CTS = cts;
    try
    {
      var ct = cts.Token;
      while (Marketplace.IsLoading() && !ct.IsCancellationRequested)
        yield return null;
      // Clients use the server's map size, which arrives after the minimap is first generated.
      while (!ConfigReady() && !ct.IsCancellationRequested)
        yield return null;
      if (ct.IsCancellationRequested) yield break;

      var textureSize = map.m_textureSize;
      var pixelSize = map.m_pixelSize;
      int size = textureSize * textureSize;
      var biomePixels = new Color32[size];
      var maskPixels = new Color32[size];
      var heightPixels = new Color[size];
      var heightArray = new float[size];
      var task = Generate(map, textureSize, pixelSize, biomePixels, maskPixels, heightPixels, heightArray, ct);
      while (!task.IsCompleted)
        yield return null;

      if (task.IsFaulted)
        Log.Error($"Minimap generation failed!\n{task.Exception}");
      else if (!ct.IsCancellationRequested && (map.m_textureSize != textureSize || map.m_pixelSize != pixelSize || map.m_heightTexture.width != textureSize))
      {
        Log.Info("Minimap size changed during generation, restarting.");
        restart = true;
      }
      else if (!ct.IsCancellationRequested)
      {
        map.m_mapTexture.SetPixels32(biomePixels);
        yield return null;
        map.m_mapTexture.Apply();
        yield return null;

        map.m_forestMaskTexture.SetPixels32(maskPixels);
        yield return null;
        map.m_forestMaskTexture.Apply();
        yield return null;

        map.m_heightTexture.SetPixels(heightPixels);
        yield return null;
        map.m_heightTexture.Apply();
        yield return null;
        // Some map mods may do stuff after generation which won't work with async.
        // So do one "fake" generate call to trigger those.
        DoFakeGenerate = true;
        map.GenerateWorldMap();
        var workers = Math.Max(1, Environment.ProcessorCount - 2);
        Log.Info($"Minimap generation finished ({stopwatch.Elapsed.TotalSeconds:F1}s, parallel, {workers} workers).");
        if (FileHelpers.LocalStorageSupport == LocalStorageSupport.Supported)
          map.SaveMapTextureDataToDisk(maskPixels, biomePixels, heightArray);
      }
      stopwatch.Stop();
    }
    finally
    {
      cts.Dispose();
      if (CTS == cts)
        CTS = null;
    }
    if (restart)
      Game.instance.StartCoroutine(Coroutine(map));
  }

  static bool ConfigReady() => !ZNet.instance || ZNet.instance.IsServer() || EWS.ConfigSync.InitialSyncDone;

  static async Task Generate(
      Minimap map, int textureSize, float pixelSize, Color32[] biomePixels, Color32[] maskPixels, Color[] heightPixels, float[] heightArray, CancellationToken ct)
  {
    await Task
        .Run(
          () =>
          {
            var wg = WorldGenerator.instance;
            var halfTextureSize = textureSize / 2;
            var halfPixelSize = pixelSize / 2f;

            // Matches BC and LAP to leave 2 cores for other uses like GUI.
            var workers = Math.Max(1, Environment.ProcessorCount - 2);
            var pOpts = new ParallelOptions
            {
              MaxDegreeOfParallelism = workers,
              CancellationToken = ct
            };

            try
            {
              Parallel.For(0, textureSize, pOpts, i =>
                  {
                    for (var j = 0; j < textureSize; j++)
                    {
                      var wx = (j - halfTextureSize) * pixelSize + halfPixelSize;
                      var wy = (i - halfTextureSize) * pixelSize + halfPixelSize;
                      var biome = wg.GetBiome(wx, wy, 0.02f, false);
                      var biomeHeight = wg.GetBiomeHeight(biome, wx, wy, out var mask, false, true);
                      var index = i * textureSize + j;
                      biomePixels[index] = map.GetPixelColor(biome);
                      maskPixels[index] = map.GetMaskColor(wx, wy, biomeHeight, biome);
                      biomeHeight = EWD.GetMinimapHeight(biomeHeight, biome);
                      heightPixels[index] = new(biomeHeight, 0f, 0f);
                      heightArray[index] = biomeHeight;
                    }
                  });
            }
            catch (OperationCanceledException)
            {
              // Expected on Game.Logout. The coroutine gates texture upload on  ct.IsCancellationRequested, so no further action is needed here.
            }
          })
        .ConfigureAwait(continueOnCapturedContext: false);
  }
}

[HarmonyPatch(typeof(Game), nameof(Game.Logout))]
public class CancelOnLogout
{
  static void Prefix()
  {
    MapGeneration.Cancel();
  }
}