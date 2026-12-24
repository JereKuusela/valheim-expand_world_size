using System;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace ExpandWorldSize;

public class Worldhalla
{
  public const string GUID = "dev.gurebu.worldhalla";
  private static Type? WorldStateType;

  public static void Apply()
  {
    if (!Chainloader.PluginInfos.TryGetValue(GUID, out var info)) return;
    WorldStateType = info.Instance?.GetType().Assembly.GetType("Worldhalla.Plugin.Core.WorldStateWrapper");
  }

  public static void RefreshStretch(bool stretched)
  {
    if (WorldStateType == null) return;
    Patches.Apply(Patcher.Harmony, stretched, WorldStateType, nameof(WorldGenerator.GetForestFactor),
      typeof(Stretch), nameof(Stretch.StretchVector3), HarmonyPatchType.Prefix, argumentTypes: [typeof(Vector3)]);
  }
}