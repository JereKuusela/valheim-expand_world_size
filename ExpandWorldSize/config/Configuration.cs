using BepInEx.Configuration;
using Common;
using Service;

namespace ExpandWorldSize;

public partial class Configuration
{
#nullable disable

  public static ConfigEntry<string> configWorldRadius;
  public static float WorldRadius => ConfigWrapper.Floats[configWorldRadius];
  public static float StrechedWorldRadius => WorldRadius / WorldStretch;
  public static ConfigEntry<string> configWorldEdgeSize;
  public static float WorldEdgeSize => ConfigWrapper.Floats[configWorldEdgeSize];
  public static float WorldTotalRadius => WorldRadius + WorldEdgeSize;
  public static float StrechedWorldTotalRadius => WorldTotalRadius / WorldStretch;
  public static ConfigEntry<int> configSaveGridSize;
  public static int SaveGridSize => configSaveGridSize.Value;
  public static ConfigEntry<string> configMapSize;
  public static float MapSize => ConfigWrapper.Floats[configMapSize];
  public static ConfigEntry<string> configMapPixelSize;
  public static float MapPixelSize => ConfigWrapper.Floats[configMapPixelSize];

  public static ConfigEntry<string> configAltitudeMultiplier;
  public static float AltitudeMultiplier => ConfigWrapper.Floats[configAltitudeMultiplier];
  public static ConfigEntry<string> configAltitudeDelta;
  public static float AltitudeDelta => ConfigWrapper.Floats[configAltitudeDelta];

  public static ConfigEntry<string> configLocationsMultiplier;
  public static float LocationsMultiplier => ConfigWrapper.Floats[configLocationsMultiplier];

  public static ConfigEntry<string> configForestMultiplier;
  public static float ForestMultiplier => ConfigWrapper.Floats[configForestMultiplier];
  public static ConfigEntry<string> configWorldStretch;
  public static ConfigEntry<string> configBiomeStretch;
  public static float WorldStretch => ConfigWrapper.Floats[configWorldStretch];
  public static float BiomeStretch => ConfigWrapper.Floats[configBiomeStretch];


  public static ConfigEntry<string> configSeed;
  public static string Seed => configSeed.Value;

  public static ConfigEntry<string> configOffsetX;
  public static float? OffsetX => ConfigWrapper.NullFloats[configOffsetX];
  public static ConfigEntry<string> configOffsetY;
  public static float? OffsetY => ConfigWrapper.NullFloats[configOffsetY];
  public static ConfigEntry<string> configHeightSeed;
  public static float? HeightSeed => ConfigWrapper.NullFloats[configHeightSeed];
  public static ConfigEntry<string> configWaterDepthMultiplier;
  public static float WaterDepthMultiplier => ConfigWrapper.Floats[configWaterDepthMultiplier];

  public static ConfigEntry<string> configAshlandsWidthRestriction;
  public static double AshlandsWidthRestriction => RestrictAshlands ? ConfigWrapper.Floats[configAshlandsWidthRestriction] : double.PositiveInfinity;
  public static ConfigEntry<string> configAshlandsLengthRestriction;
  public static double AshlandsLengthRestriction => RestrictAshlands ? ConfigWrapper.Floats[configAshlandsLengthRestriction] : double.PositiveInfinity;

  public static ConfigEntry<bool> configRestrictAshlands;
  public static bool RestrictAshlands => configRestrictAshlands.Value;
  public static ConfigEntry<bool> configAshlandsGap;
  public static bool AshlandsGap => configAshlandsGap.Value;
  public static ConfigEntry<bool> configDeepNorthGap;
  public static bool DeepNorthGap => configDeepNorthGap.Value;
  public static ConfigEntry<bool> configSwapPoles;
  public static bool SwapPoles => configSwapPoles.Value;
  public static ConfigEntry<bool> configScalePoleWobble;
  public static bool ScalePoleWobble => configScalePoleWobble.Value;
  public static ConfigEntry<bool> configFixWaterColor;
  public static bool FixWaterColor => configFixWaterColor.Value;
  public static ConfigEntry<bool> configRemoveAshlandsWater;
  public static bool RemoveAshlandsWater => configRemoveAshlandsWater.Value;
  public static ConfigEntry<bool> configFixPoleShaders;
  public static bool FixPoleShaders => configFixPoleShaders.Value;
  public static ConfigEntry<bool> configFixPoleShadersWater;
  public static bool FixPoleShadersWater => configFixPoleShadersWater.Value;
  public static ConfigEntry<bool> configScaleYggdrasil;
  public static bool ScaleYggdrasil => configScaleYggdrasil.Value;
#nullable enable
  public static void Init(ConfigWrapper wrapper)
  {
    var section = "1. General";
    configWorldRadius = wrapper.BindFloat(section, "World radius", 10000f, Regen.ZoneGrid | Regen.Minimap | Regen.World, "Radius of the world in meters (excluding the edge).");
    configWorldEdgeSize = wrapper.BindFloat(section, "World edge size", 500f, Regen.ZoneGrid | Regen.Minimap | Regen.World, "Size of the edge area in meters (added to the radius for the total size).");
    configSaveGridSize = wrapper.Bind(section, "Save system size", 0, Regen.ZoneGrid | Regen.World, "Size of the save system grid. When zero, automatically calculated from the world size.");
    configMapSize = wrapper.BindFloat(section, "Minimap size", 1f, Regen.Minimap, "Increases the minimap size, but also significantly increases the generation time.");
    configMapPixelSize = wrapper.BindFloat(section, "Minimap pixel size", 0f, Regen.Minimap, "Decreases the minimap detail, but doesn't affect the generation time. Automatically calculated when zero.");
    configWorldStretch = wrapper.BindFloat(section, "Stretch world", 1f, Regen.World, "Stretches the world to a bigger area.");
    configBiomeStretch = wrapper.BindFloat(section, "Stretch biomes", 1f, Regen.World, "Stretches the biomes to a bigger area.");

    configForestMultiplier = wrapper.BindFloat(section, "Forest multiplier", 1f, Regen.World, "Multiplies the amount of forest.");
    configAltitudeMultiplier = wrapper.BindFloat(section, "Altitude multiplier", 1f, Regen.World, "Multiplies the altitude.");
    configAltitudeDelta = wrapper.BindFloat(section, "Altitude delta", 0f, Regen.World, "Adds to the altitude.");
    configWaterDepthMultiplier = wrapper.BindFloat(section, "Water depth multiplier", 1f, Regen.World, "Multplies the water depth.");
    configLocationsMultiplier = wrapper.BindFloat(section, "Locations", 1f, Regen.World, "Multiplies the max amount of locations.");
    configOffsetX = wrapper.BindFloat(section, "Offset X", null, Regen.World);
    configOffsetY = wrapper.BindFloat(section, "Offset Y", null, Regen.World);
    configSeed = wrapper.Bind(section, "Seed", "", Regen.Seed | Regen.World);
    configHeightSeed = wrapper.BindFloat(section, "Height variation seed", null, Regen.World);
    configScaleYggdrasil = wrapper.Bind(section, "Scale Yggdrasil position", true, Regen.Patches, "When enabled, the distance of the Yggdrasil branch in the sky follows the world size.");


    section = "2. Poles";
    configRestrictAshlands = wrapper.Bind(section, "Restrict Ashlands position", true, Regen.World, "When enabled, restricts Ashlands biome position.");
    configAshlandsWidthRestriction = wrapper.BindFloat(section, "Ashlands width restriction", 7500f, Regen.World, "How wide is the Ashlands biome (meters).");
    configAshlandsLengthRestriction = wrapper.BindFloat(section, "Ashlands length restriction", 1000f, Regen.World, "How long/deep is the Ashlands biome (meters).");
    configAshlandsGap = wrapper.Bind(section, "Ashlands gap", true, Regen.World, "When enabled, Ashlands biome has an Ocean gap above it.");
    configDeepNorthGap = wrapper.Bind(section, "Deep North gap", true, Regen.World, "When enabled, Deep North biome has an Ocean gap below it.");
    configSwapPoles = wrapper.Bind(section, "Swap poles", false, Regen.World | Regen.Patches, "When enabled, Ashlands and Deep North swap places.");
    configScalePoleWobble = wrapper.Bind(section, "Scale wobble with world size", false, Regen.World | Regen.Patches, "When enabled, the wobble of the pole borders is 1% of the world radius instead of fixed 100 meters.");
    configRemoveAshlandsWater = wrapper.Bind(section, "Remove Ashlands water", false, Regen.Water, "When enabled, the red water color is completely removed.");
    configFixWaterColor = wrapper.Bind(section, "Fix water color", true, Regen.Water, "When enabled, fixes the water color to match the current biome.");
    configFixPoleShaders = wrapper.Bind(section, "Fix pole shaders", true, Regen.Patches, "When enabled, the snow and other effects follow the world radius.");
    configFixPoleShadersWater = wrapper.Bind(section, "Fix pole shaders (water)", false, Regen.Patches, "When enabled, the water shader is also patched. Experimental.");
    WaterColor.Refresh();
  }
}