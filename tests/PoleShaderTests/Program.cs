// Offline checks of the pole shader patchers against the installed game. Not shipped.
// Usage: dotnet run --project tests/PoleShaderTests [-- --full]   (--full also patches the 756 MB bundle at every radius)
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AssetsTools.NET.Extra;
using Common;
using LZ4ps;

namespace PoleShaderTests;

public static class Program
{
  private static int Passed;
  private static int Failed;
  private static int Skipped;

  public static int Main(string[] args)
  {
    var full = args.Contains("--full");
    var bundles = FindBundles();
    Console.WriteLine($"Bundles: {bundles}");
    Fit();
    Cache(bundles);
    // Only some ring settings changed: literals that stay the same must still count as found.
    var partial = PoleRings.FromFractions(10000f, new PoleFraction(1.2f, 0.4f, 0.02f), PoleRings.DefaultFraction);
    foreach (var platform in new[] { ShaderBundlePatcher.Direct3D, ShaderBundlePatcher.Vulkan })
      Bundle(bundles, "b7b69eaf", PoleShaderTargets.All.Where(t => t.Bundle == "b7b69eaf").ToList(), partial, platform, 10000f);
    var radiusOnly = PoleRings.FromFractions(10000f, new PoleFraction(1.5f, 0.4f, 0.01f), new PoleFraction(1.5f, 0.4f, 0.01f));
    Bundle(bundles, "b7b69eaf", PoleShaderTargets.All.Where(t => t.Bundle == "b7b69eaf").ToList(), radiusOnly, ShaderBundlePatcher.Direct3D, 10000f);
    foreach (var radius in new[] { 15000f, 20000f, 30000f })
    {
      var rings = PoleRings.FromFractions(radius, PoleRings.DefaultFraction, PoleRings.DefaultFraction);
      foreach (var group in PoleShaderTargets.All.GroupBy(t => t.Bundle))
      {
        if (group.Key == "c4210710" && !full && radius != 20000f) continue;
        foreach (var platform in new[] { ShaderBundlePatcher.Direct3D, ShaderBundlePatcher.Vulkan, ShaderBundlePatcher.OpenGLCore })
          Bundle(bundles, group.Key, group.ToList(), rings, platform, radius);
      }
    }
    Console.WriteLine($"{Passed} passed, {Failed} failed, {Skipped} skipped.");
    return Failed == 0 ? 0 : 1;
  }

  private static string FindBundles()
  {
    var game = Environment.GetEnvironmentVariable("VALHEIM_DIR");
    if (string.IsNullOrEmpty(game))
    {
      var dir = AppContext.BaseDirectory;
      while (dir != null && !File.Exists(Path.Combine(dir, "Directory.Build.props.user"))) dir = Path.GetDirectoryName(dir);
      var text = dir == null ? "" : File.ReadAllText(Path.Combine(dir, "Directory.Build.props.user"));
      game = Regex.Match(text, "<ValheimDir>(.*?)</ValheimDir>").Groups[1].Value;
    }
    return Path.Combine(game, "valheim_Data", "StreamingAssets", "SoftRef", "Bundles");
  }

  private static void Check(string name, bool ok, string detail = "")
  {
    if (ok) Passed++;
    else Failed++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name} {(ok ? "" : detail)}");
  }

  private static void Fit()
  {
    Check("Fit 24000", GlslPatcher.Fit(24000, 7) == "24000.0");
    Check("Fit keeps width", GlslPatcher.Fit(17981.25, 7).Length == 7);
    Check("Fit precision", Math.Abs(double.Parse(GlslPatcher.Fit(17981.25, 7).Trim(), System.Globalization.CultureInfo.InvariantCulture) - 17981.25) < 0.1);
    Check("Fit wobble", GlslPatcher.Fit(200, 5) == "200.0");
    Check("Fit small", GlslPatcher.Fit(50, 5).Length == 5);
    try
    {
      GlslPatcher.Fit(123456789, 2);
      Check("Fit too long throws", false);
    }
    catch (PoleShaderException)
    {
      Check("Fit too long throws", true);
    }
    Glsl();
  }

  // The game's bundles hold no GLSL on Windows, so the statement guard is checked with made-up programs.
  private static void Glsl()
  {
    var rings = PoleRings.FromFractions(20000f, PoleRings.DefaultFraction, PoleRings.DefaultFraction);
    string Run(string text, out bool threw)
    {
      var data = System.Text.Encoding.ASCII.GetBytes(text);
      try
      {
        GlslPatcher.Patch(data, rings);
        threw = false;
      }
      catch (PoleShaderException)
      {
        threw = true;
      }
      return System.Text.Encoding.ASCII.GetString(data);
    }
    var known = "a = b * 100.0 + 12000.0;\nc = d + 4000.0;\ne = f * vec2(100.0, 100.0) + vec2(12000.0, 12000.0);";
    Check("GLSL known statements", Run(known, out var threw) == "a = b * 200.0 + 24000.0;\nc = d + 8000.0;\ne = f * vec2(200.0, 200.0) + vec2(24000.0, 24000.0);" && !threw);
    Run("a = b * 100.0 + 12000.0;\nx = 12000.0 * y;", out threw);
    Check("GLSL unknown radius statement throws", threw);
    Run("a = b * 100.0 + 12000.0;\nx = y;\nc = d * 4000.0;", out threw);
    Check("GLSL unknown offset statement throws", threw);
    Run("c = d + 4000.0;\n" + string.Concat(Enumerable.Repeat("x = y;\n", 100)) + "a = b * 100.0 + 12000.0;", out threw);
    Check("GLSL far offset throws", threw);
    Check("GLSL without ring is untouched", Run("c = d + 4000.0;", out threw) == "c = d + 4000.0;" && !threw);
  }

  private static void Cache(string bundles)
  {
    var rings = PoleRings.FromFractions(20000f, PoleRings.DefaultFraction, PoleRings.DefaultFraction);
    var root = Path.Combine(Path.GetTempPath(), "poleshader-tests-" + Guid.NewGuid().ToString("N"));
    try
    {
      var fake = Path.Combine(root, "bundles");
      Directory.CreateDirectory(fake);
      File.WriteAllText(Path.Combine(fake, "b7b69eaf"), "not a bundle");
      var cache = Path.Combine(root, "cache");
      var messages = new List<string>();
      void Log(string message, bool warning) => messages.Add(message);
      PoleShaderCache.Build(fake, cache, rings, false, ShaderBundlePatcher.Direct3D, "1", Log);
      Check("Unreadable bundle writes a marker", Directory.Exists(cache) && Directory.GetFiles(cache, "*.failed").Length == 1);
      messages.Clear();
      PoleShaderCache.Build(fake, cache, rings, false, ShaderBundlePatcher.Direct3D, "1", Log);
      Check("Marker stops a retry for the same version", !messages.Any(m => m.Contains("failed to patch")));
      messages.Clear();
      PoleShaderCache.Build(fake, cache, rings, false, ShaderBundlePatcher.Direct3D, "2", Log);
      Check("A new version retries", messages.Any(m => m.Contains("failed to patch")));

      var real = Path.Combine(bundles, "b7b69eaf");
      var a = PoleShaderCache.FilePath(cache, "b7b69eaf", real, rings, false, ShaderBundlePatcher.Direct3D);
      var b = PoleShaderCache.FilePath(cache, "b7b69eaf", real, rings, false, ShaderBundlePatcher.Direct3D);
      var c = PoleShaderCache.FilePath(cache, "b7b69eaf", real, rings, false, ShaderBundlePatcher.Vulkan);
      Check("Cache file name is stable and per platform", a == b && a != c);
    }
    finally
    {
      try { Directory.Delete(root, true); } catch (IOException) { }
    }
  }

  private static void Bundle(string bundles, string name, List<ShaderTarget> targets, PoleRings rings, int platform, float radius)
  {
    var label = $"{name} p{platform} r{radius}";
    var source = Path.Combine(bundles, name);
    var output = Path.Combine(Path.GetTempPath(), $"poleshader-{Guid.NewGuid():N}.bundle");
    try
    {
      var result = ShaderBundlePatcher.Patch(source, output, rings, targets, platform);
      var failures = new List<string>();
      foreach (var pair in result.Shaders)
      {
        var stats = pair.Value;
        if (stats.Radii == 0 || stats.Offsets == 0) failures.Add($"{pair.Key}: no ring literals");
        Console.WriteLine($"     {pair.Key}: {stats.Containers} programs, {stats.Radii} radii, {stats.Offsets} offsets, {stats.Wobbles} wobbles");
      }
      failures.AddRange(Verify(output, platform, rings));
      Check(label, failures.Count == 0, string.Join("; ", failures));
    }
    catch (PoleShaderException e) when (platform == ShaderBundlePatcher.OpenGLCore && e.Message.Contains("no ring to patch"))
    {
      Skipped++;
      Console.WriteLine($"SKIP {label} (no programs for this API)");
    }
    catch (Exception e)
    {
      Check(label, false, e.Message);
    }
    finally
    {
      try { File.Delete(output); } catch (IOException) { }
    }
  }

  // Reads the patched programs back: valid DXBC checksums, the new ring values present, the old ones gone from GLSL.
  private static List<string> Verify(string path, int platform, PoleRings rings)
  {
    var failures = new List<string>();
    var manager = new AssetsManager();
    try
    {
      var bundle = manager.LoadBundleFile(path, false);
      var instance = manager.LoadAssetsFileFromBundle(bundle, 0, false);
      foreach (var info in instance.file.GetAssetsOfType(AssetClassID.Shader))
      {
        var shader = manager.GetBaseField(instance, info);
        var nameField = shader["m_ParsedForm"]["m_Name"];
        var name = (nameField.IsDummy ? shader["m_Name"] : nameField).AsString;
        var platforms = shader["platforms"]["Array"].Children.Select(c => c.AsUInt).ToList();
        var blob = shader["compressedBlob"]["Array"].AsByteArray;
        var radiusBits = PoleLiterals.Bits((float)rings.DeepNorth.Radius);
        var found = false;
        for (var p = 0; p < platforms.Count; p++)
        {
          if (platforms[p] != platform) continue;
          var count = shader["offsets"]["Array"][p]["Array"].Children.Count;
          for (var k = 0; k < count; k++)
          {
            var offset = shader["offsets"]["Array"][p]["Array"][k].AsUInt;
            var length = shader["compressedLengths"]["Array"][p]["Array"][k].AsUInt;
            var size = shader["decompressedLengths"]["Array"][p]["Array"][k].AsUInt;
            var stored = new byte[length];
            Array.Copy(blob, offset, stored, 0, length);
            var data = length == size ? stored : LZ4Codec.Decode32(stored, 0, stored.Length, (int)size);
            if (platform == ShaderBundlePatcher.Direct3D) VerifyChecksums(data, name, failures);
            if (platform == ShaderBundlePatcher.OpenGLCore && Regex.IsMatch(System.Text.Encoding.ASCII.GetString(data), @"(?<![\w.])(12000\.0|11987\.5)(?!\w)"))
              failures.Add($"{name}: a vanilla radius is left in GLSL");
            if (platform != ShaderBundlePatcher.OpenGLCore && ContainsBits(data, radiusBits)) found = true;
          }
        }
        if (platform != ShaderBundlePatcher.OpenGLCore && !found && platforms.Contains((uint)platform)) failures.Add($"{name}: the new radius is not in any program");
      }
    }
    finally
    {
      manager.UnloadAll();
    }
    return failures;
  }

  private static void VerifyChecksums(byte[] data, string name, List<string> failures)
  {
    var bad = 0;
    for (var i = 0; i + 36 <= data.Length; i++)
    {
      if (data[i] != 'D' || data[i + 1] != 'X' || data[i + 2] != 'B' || data[i + 3] != 'C') continue;
      var total = BitConverter.ToInt32(data, i + 24);
      if (total < 36 || i + total > data.Length) continue;
      var sum = DxbcPatcher.Checksum(data, i, total);
      for (var b = 0; b < 16; b++)
        if (data[i + 4 + b] != sum[b])
        {
          bad++;
          break;
        }
      i += total - 1;
    }
    if (bad > 0) failures.Add($"{name}: {bad} DXBC checksums are wrong");
  }

  private static bool ContainsBits(byte[] data, uint bits)
  {
    for (var i = 0; i + 4 <= data.Length; i++)
      if (BitConverter.ToUInt32(data, i) == bits) return true;
    return false;
  }
}
