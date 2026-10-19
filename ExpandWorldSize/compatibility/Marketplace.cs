using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using Service;

namespace ExpandWorldSize;

public class Marketplace
{
  public const string GUID = "MarketplaceAndServerNPCs";
  private static Assembly? MarketplaceAssembly;
  private static FieldInfo? IsLoadingField;
  public static void Apply()
  {
    if (!Chainloader.PluginInfos.TryGetValue(GUID, out var info)) return;
    MarketplaceAssembly = info.Instance.GetType().Assembly;
    var type = MarketplaceAssembly.GetType("API.ClientSide");
    if (type == null) return;
    IsLoadingField = AccessTools.Field(type, "FillingTerritoryData");
    if (IsLoadingField == null) return;
    Log.Info("\"Marketplace\" detected. Applying compatibility.");
  }

  public static bool IsLoading()
  {
    if (IsLoadingField == null) return false;
    return (bool)IsLoadingField.GetValue(null);
  }
}
