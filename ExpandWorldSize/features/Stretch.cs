using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Service;
using UnityEngine;

namespace ExpandWorldSize;


public class Stretch
{
  public static IEnumerable<CodeInstruction> StretchIsAshlandsTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    return new CodeMatcher(instructions)
      .MatchForward(false, new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands))))
      .MatchBack(false, new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(Vector3), nameof(Vector3.z))))
      .Advance(1)
      .InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, Configuration.WorldStretch))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Div))
      .MatchBack(false, new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(Vector3), nameof(Vector3.x))))
      .Advance(1)
      .InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, Configuration.WorldStretch))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Div))
      .InstructionEnumeration();
  }
  private static readonly MethodInfo IsAshlandsMethod = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands));
  private static readonly MethodInfo IsDeepnorthMethod = AccessTools.Method(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth));
  private static readonly FieldInfo Vector3X = AccessTools.Field(typeof(Vector3), nameof(Vector3.x));
  private static readonly FieldInfo Vector3Y = AccessTools.Field(typeof(Vector3), nameof(Vector3.y));
  private static readonly FieldInfo Vector3Z = AccessTools.Field(typeof(Vector3), nameof(Vector3.z));

  // Divides the (x, z) arguments of the first call to the method by the stretch.
  // Vanilla EnvMan passes the camera height instead of z to IsDeepnorth, so that can be swapped.
  private static CodeMatcher DivideRingArguments(CodeMatcher matcher, MethodInfo method, bool heightToZ)
  {
    var stretch = Configuration.WorldStretch;
    matcher.Start().MatchForward(false, new CodeMatch(OpCodes.Call, method));
    if (matcher.IsInvalid)
    {
      Log.Warning($"Failed to find a call to {method.Name}.");
      return matcher.Start();
    }
    matcher.MatchBack(false, new CodeMatch(OpCodes.Ldfld, heightToZ ? Vector3Y : Vector3Z));
    if (matcher.IsInvalid)
    {
      Log.Warning($"Failed to find the second argument of {method.Name}.");
      return matcher.Start();
    }
    if (heightToZ) matcher.SetOperandAndAdvance(Vector3Z);
    else matcher.Advance(1);
    if (stretch != 1f)
      matcher.InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, stretch), new CodeInstruction(OpCodes.Div));
    matcher.MatchBack(false, new CodeMatch(OpCodes.Ldfld, Vector3X));
    if (matcher.IsInvalid)
    {
      Log.Warning($"Failed to find the first argument of {method.Name}.");
      return matcher.Start();
    }
    matcher.Advance(1);
    if (stretch != 1f)
      matcher.InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, stretch), new CodeInstruction(OpCodes.Div));
    return matcher.Start();
  }

  public static IEnumerable<CodeInstruction> StretchIsAshlandsDeepNorthTranspiler(IEnumerable<CodeInstruction> instructions)
  {
    var matcher = new CodeMatcher(instructions);
    matcher = DivideRingArguments(matcher, IsAshlandsMethod, false);
    matcher = DivideRingArguments(matcher, IsDeepnorthMethod, true);
    return matcher.InstructionEnumeration();
  }
  public static IEnumerable<CodeInstruction> TranspilerPaintCleared(IEnumerable<CodeInstruction> instructions)
  {
    var matcher = new CodeMatcher(instructions);
    matcher = DivideRingArguments(matcher, IsDeepnorthMethod, false);
    return matcher.InstructionEnumeration();
  }
  [HarmonyPriority(Priority.HigherThanNormal)]
  public static void DeepNorthWaveFade(ref float wx, ref float wy)
  {
    wx /= Configuration.WorldStretch;
    wy /= Configuration.WorldStretch;
  }
  [HarmonyPriority(Priority.HigherThanNormal)]
  public static void StretchVector3(ref Vector3 __0)
  {
    // __0 applies to first argument regardless of the method.
    __0 = __0 with { x = __0.x / Configuration.WorldStretch, z = __0.z / Configuration.WorldStretch };
  }
  [HarmonyPriority(Priority.HigherThanNormal)]
  public static void GetMaskColor(ref float wx, ref float wy)
  {
    wx /= Configuration.WorldStretch;
    wy /= Configuration.WorldStretch;
  }
  [HarmonyPriority(Priority.HigherThanNormal)]
  public static void GetBiomeHeight(ref float wx, ref float wy)
  {
    wx /= Configuration.WorldStretch;
    wy /= Configuration.WorldStretch;
  }
  [HarmonyPriority(Priority.HigherThanNormal)]
  public static void GetBiome(ref float wx, ref float wy)
  {
    // Stretch should "slow down" both GetBaseHeight and PerlinNoise.
    // So this is the easiest way to do it.
    // Alternatively could transpile each usage.
    wx /= Configuration.WorldStretch;
    wy /= Configuration.WorldStretch;
  }

  public static CodeMatcher Replace(CodeMatcher matcher, OpCode code)
  {
    if (Configuration.WorldStretch == 1f) return matcher;
    return matcher
      .MatchForward(false, new CodeMatch(code))
      .Advance(1)
      .InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, Configuration.WorldStretch))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Div));
  }
  public static CodeMatcher ReplaceBiome(CodeMatcher matcher)
  {
    if (Configuration.BiomeStretch == 1f) return matcher;
    return matcher
      .MatchForward(false, new(OpCodes.Ldarg_1), new(OpCodes.Conv_R8), new(OpCodes.Add))
      .Advance(1)
      .InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, Configuration.BiomeStretch))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Div))
      .MatchForward(false, new(OpCodes.Ldarg_2), new(OpCodes.Conv_R8), new(OpCodes.Add))
      .Advance(1)
      .InsertAndAdvance(new CodeInstruction(OpCodes.Ldc_R4, Configuration.BiomeStretch))
      .InsertAndAdvance(new CodeInstruction(OpCodes.Div));
  }

  public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
  {
    CodeMatcher matcher = new(instructions);
    matcher = ReplaceBiome(matcher);
    matcher = ReplaceBiome(matcher);
    matcher = ReplaceBiome(matcher);
    matcher = ReplaceBiome(matcher);
    matcher = new(matcher.InstructionEnumeration());

    matcher = Helper.Replace(matcher, 2000f, 0.2f * Configuration.StrechedWorldRadius);
    matcher = Helper.Replace(matcher, 6000d, 0.6 * Configuration.StrechedWorldRadius);
    matcher = Helper.Replace(matcher, 10000f, Configuration.StrechedWorldRadius);
    matcher = Helper.Replace(matcher, 3000d, 0.3 * Configuration.StrechedWorldRadius);
    matcher = Helper.Replace(matcher, 8000f, 0.8f * Configuration.StrechedWorldRadius);
    matcher = Helper.Replace(matcher, 600d, 0.06 * Configuration.StrechedWorldRadius);
    matcher = Helper.Replace(matcher, 6000f, 0.6f * Configuration.StrechedWorldRadius);
    matcher = Helper.Replace(matcher, 5000d, 0.5 * Configuration.StrechedWorldRadius);
    return matcher.InstructionEnumeration();
  }


  public static IEnumerable<CodeInstruction> TranspilerGetBiomeHeight(IEnumerable<CodeInstruction> instructions)
  {
    CodeMatcher matcher = new(instructions);
    matcher = Helper.Replace(matcher, 10500f, Configuration.StrechedWorldTotalRadius);
    return matcher.InstructionEnumeration();
  }

  public static void PrefixGenerateAltBiomes()
  {
    foreach (var altBiome in AltBiomeList.m_altBiomes)
    {
      altBiome.m_minDistanceFromCenter *= Configuration.WorldStretch;
      altBiome.m_aboveWorldX *= Configuration.WorldStretch;
      altBiome.m_belowWorldX *= Configuration.WorldStretch;
      altBiome.m_aboveWorldY *= Configuration.WorldStretch;
      altBiome.m_belowWorldY *= Configuration.WorldStretch;
    }
  }
  public static void FinalizerGenerateAltBiomes()
  {
    foreach (var altBiome in AltBiomeList.m_altBiomes)
    {
      altBiome.m_minDistanceFromCenter /= Configuration.WorldStretch;
      altBiome.m_aboveWorldX /= Configuration.WorldStretch;
      altBiome.m_belowWorldX /= Configuration.WorldStretch;
      altBiome.m_aboveWorldY /= Configuration.WorldStretch;
      altBiome.m_belowWorldY /= Configuration.WorldStretch;
    }
  }
}


