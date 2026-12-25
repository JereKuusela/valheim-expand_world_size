using HarmonyLib;
using UnityEngine;
namespace ExpandWorldSize;

// The sky tree is a mesh at a fixed world position, so bigger worlds can reach it.
[HarmonyPatch(typeof(EnvMan), nameof(EnvMan.Awake))]
public class Yggdrasil
{
  private static Transform? Branch;
  private static Vector3 VanillaPosition;

  public static void Refresh(EnvMan obj)
  {
    var branch = obj.transform.Find("YggdrasilBranch/branch");
    if (!branch) return;
    if (branch != Branch)
    {
      Branch = branch;
      VanillaPosition = branch.localPosition;
    }
    var scale = Configuration.ScaleYggdrasil ? Configuration.WorldRadius / 10000f : 1f;
    branch.localPosition = VanillaPosition * scale;
  }

  static void Postfix(EnvMan __instance) => Refresh(__instance);
}
