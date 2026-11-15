using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Service;

namespace ExpandWorldSize;

public class GetAshlandsHeight
{
  public static readonly double DefaultWidthRestriction = 7500f;
  public static readonly double DefaultLengthRestriction = 1000f;

  public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
  {
    var matcher = new CodeMatcher(instructions);
    matcher.MatchForward(false, new CodeMatch(OpCodes.Ldc_R8, 1000.0));
    if (matcher.IsInvalid)
    {
      Log.Warning("Failed to find the Ashlands length restriction constant.");
      return matcher.InstructionEnumeration();
    }
    var lengthIndex = matcher.Pos;

    matcher.MatchForward(false, new CodeMatch(OpCodes.Ldc_R8, 7500.0));
    if (matcher.IsInvalid)
    {
      Log.Warning("Failed to find the Ashlands width restriction constant.");
      return matcher.InstructionEnumeration();
    }
    var widthIndex = matcher.Pos;

    matcher.Start().Advance(lengthIndex).SetOperandAndAdvance(Configuration.AshlandsLengthRestriction);
    matcher.Start().Advance(widthIndex).SetOperandAndAdvance(Configuration.AshlandsWidthRestriction);
    return matcher.InstructionEnumeration();
  }
}

public class Poles
{
  public static bool DisableGap(ref double __result)
  {
    __result = 1d;
    return false;
  }
}
