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
    if (args.Contains("--scan"))
    {
      Scan(bundles);
      return 0;
    }
    if (args.Contains("--disasm"))
    {
      Disasm(bundles);
      return 0;
    }
    if (args.Contains("--altitude"))
    {
      Whole = true;
      Scan(bundles);
      return 0;
    }
    if (args.Contains("--dump"))
    {
      Scan(bundles, "Custom/Water");
      return 0;
    }
    Fit();
    Cache(bundles);
    Frequency(bundles);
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

  // Lists the immediate constants within 60 tokens of a ring radius in the Direct3D programs, to see what else could be patched.
  private static void Scan(string bundles, string? dumpFilter = null)
  {
    var names = PoleShaderTargets.All.Select(t => t.Name).ToList();
    var radii = new HashSet<uint> { PoleLiterals.Bits(12000f), PoleLiterals.Bits(11987.5f) };
    foreach (var bundleName in Whole ? new[] { "b7b69eaf", "c4210710", "eb7a4308" } : new[] { "b7b69eaf", "eb7a4308" })
    {
      var manager = new AssetsManager();
      var bundle = manager.LoadBundleFile(Path.Combine(bundles, bundleName), false);
      var instance = manager.LoadAssetsFileFromBundle(bundle, 0, false);
      foreach (var info in instance.file.GetAssetsOfType(AssetClassID.Shader))
      {
        var shader = manager.GetBaseField(instance, info);
        var nameField = shader["m_ParsedForm"]["m_Name"];
        var name = (nameField.IsDummy ? shader["m_Name"] : nameField).AsString;
        if (!names.Contains(name)) continue;
        var scalars = new Dictionary<float, int>();
        var tuples = new Dictionary<string, int>();
        var vulkan = new Dictionary<string, int>();
        var platforms = shader["platforms"]["Array"].Children.Select(c => c.AsUInt).ToList();
        var blob = shader["compressedBlob"]["Array"].AsByteArray;
        for (var p = 0; p < platforms.Count; p++)
        {
          if (platforms[p] != ShaderBundlePatcher.Direct3D && platforms[p] != ShaderBundlePatcher.Vulkan) continue;
          var count = shader["offsets"]["Array"][p]["Array"].Children.Count;
          for (var k = 0; k < count; k++)
          {
            var offset = shader["offsets"]["Array"][p]["Array"][k].AsUInt;
            var length = shader["compressedLengths"]["Array"][p]["Array"][k].AsUInt;
            var size = shader["decompressedLengths"]["Array"][p]["Array"][k].AsUInt;
            var stored = new byte[length];
            Array.Copy(blob, offset, stored, 0, length);
            var data = length == size ? stored : LZ4Codec.Decode32(stored, 0, stored.Length, (int)size);
            if (platforms[p] == ShaderBundlePatcher.Direct3D) ScanDxbc(data, radii, scalars, tuples, dumpFilter == name ? name : null);
            else ScanVulkan(data, vulkan);
          }
        }
        Console.WriteLine($"== {name}");
        if (Whole) Console.WriteLine($"ring containers: {Containers}");
        if (Whole) Console.WriteLine("heights 50..130: " + string.Join(", ", scalars.Where(s => Math.Abs(s.Key) >= 50 && Math.Abs(s.Key) <= 130).OrderBy(s => s.Key).Select(s => $"{s.Key.ToString(System.Globalization.CultureInfo.InvariantCulture)}x{s.Value}")));
        Containers = 0;
        foreach (var program in vulkan.OrderByDescending(v => v.Value).Take(8)) Console.WriteLine($"  vulkan program (12000s, 20s, 100s, 4000s) {program.Key} x{program.Value}");
        Console.WriteLine("scalars: " + string.Join(", ", scalars.OrderByDescending(s => s.Value).Take(30).Select(s => $"{s.Key.ToString(System.Globalization.CultureInfo.InvariantCulture)}x{s.Value}")));
        foreach (var tuple in tuples.OrderByDescending(t => t.Value).Take(15)) Console.WriteLine($"  vec4 {tuple.Key} x{tuple.Value}");
      }
      manager.UnloadAll();
    }
  }

  [System.Runtime.InteropServices.DllImport("d3dcompiler_47.dll")]
  private static extern int D3DDisassemble(byte[] data, UIntPtr size, uint flags, string? comments, out IntPtr blob);

  [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
  private delegate IntPtr BlobPointer(IntPtr self);

  [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.StdCall)]
  private delegate UIntPtr BlobSize(IntPtr self);

  private static string Disassemble(byte[] dxbc)
  {
    if (D3DDisassemble(dxbc, (UIntPtr)dxbc.Length, 0, null, out var blob) != 0) return "";
    var table = System.Runtime.InteropServices.Marshal.ReadIntPtr(blob);
    var pointer = System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer<BlobPointer>(System.Runtime.InteropServices.Marshal.ReadIntPtr(table, 3 * IntPtr.Size));
    var size = System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer<BlobSize>(System.Runtime.InteropServices.Marshal.ReadIntPtr(table, 4 * IntPtr.Size));
    var text = System.Runtime.InteropServices.Marshal.PtrToStringAnsi(pointer(blob), (int)size(blob));
    System.Runtime.InteropServices.Marshal.Release(blob);
    return text ?? "";
  }

  // Prints the first ring program of each shader around the constants that look like altitudes.
  private static void Disasm(string bundles)
  {
    var needles = new Dictionary<string, string[]>
    {
      ["Custom/Heightmap"] = ["80.0", "-100.0"],
      ["Custom/Vegetation"] = ["-85.0"],
      ["Custom/StaticRock"] = ["-90.0"],
      ["Custom/Piece"] = ["-90.0"],
    };
    foreach (var bundleName in new[] { "b7b69eaf", "c4210710" })
    {
      var manager = new AssetsManager();
      var bundle = manager.LoadBundleFile(Path.Combine(bundles, bundleName), false);
      var instance = manager.LoadAssetsFileFromBundle(bundle, 0, false);
      foreach (var info in instance.file.GetAssetsOfType(AssetClassID.Shader))
      {
        var shader = manager.GetBaseField(instance, info);
        var nameField = shader["m_ParsedForm"]["m_Name"];
        var name = (nameField.IsDummy ? shader["m_Name"] : nameField).AsString;
        if (!needles.TryGetValue(name, out var wanted)) continue;
        var platforms = shader["platforms"]["Array"].Children.Select(c => c.AsUInt).ToList();
        var blob = shader["compressedBlob"]["Array"].AsByteArray;
        var done = false;
        for (var p = 0; p < platforms.Count && !done; p++)
        {
          if (platforms[p] != ShaderBundlePatcher.Direct3D) continue;
          var count = shader["offsets"]["Array"][p]["Array"].Children.Count;
          for (var k = 0; k < count && !done; k++)
          {
            var offset = shader["offsets"]["Array"][p]["Array"][k].AsUInt;
            var length = shader["compressedLengths"]["Array"][p]["Array"][k].AsUInt;
            var size = shader["decompressedLengths"]["Array"][p]["Array"][k].AsUInt;
            var stored = new byte[length];
            Array.Copy(blob, offset, stored, 0, length);
            var data = length == size ? stored : LZ4Codec.Decode32(stored, 0, stored.Length, (int)size);
            for (var i = 0; i + 36 <= data.Length && !done; i++)
            {
              if (data[i] != 'D' || data[i + 1] != 'X' || data[i + 2] != 'B' || data[i + 3] != 'C') continue;
              var total = BitConverter.ToInt32(data, i + 24);
              if (total < 36 || i + total > data.Length) continue;
              var text = Disassemble(data.AsSpan(i, total).ToArray());
              i += total - 1;
              if (!text.Contains("12000.0") || !wanted.All(w => text.Contains(w))) continue;
              done = true;
              var lines = text.Split('\n');
              Console.WriteLine($"== {name} ({lines.Length} lines)");
              var printed = new HashSet<int>();
              for (var n = 0; n < lines.Length; n++)
              {
                if (!wanted.Any(w => lines[n].Contains(w)) && !lines[n].Contains("12000.0")) continue;
                for (var c = Math.Max(0, n - 4); c <= Math.Min(lines.Length - 1, n + 2); c++)
                  if (printed.Add(c)) Console.WriteLine($"{c,4}: {lines[c].TrimEnd()}");
                Console.WriteLine("  ...");
              }
            }
          }
        }
      }
      manager.UnloadAll();
    }
  }

  private static int Dumped;
  private static bool Whole;
  private static int Containers;

  // Counts of the ring constants in each Vulkan program, to see whether the frequency is shared with other math.
  private static void ScanVulkan(byte[] data, Dictionary<string, int> histogram)
  {
    uint[] bits = [PoleLiterals.Bits(12000f), PoleLiterals.Bits(20f), PoleLiterals.Bits(100f), PoleLiterals.Bits(4000f)];
    var programs = BitConverter.ToInt32(data, 0);
    if (programs < 0 || programs > 100000 || 4 + 12L * programs > data.Length) return;
    for (var i = 0; i < programs; i++)
    {
      var start = BitConverter.ToInt32(data, 4 + 12 * i);
      var length = BitConverter.ToInt32(data, 8 + 12 * i);
      if (start < 0 || length < 0 || start + (long)length > data.Length) continue;
      var counts = new int[4];
      for (var x = start; x + 4 <= start + length; x++)
      {
        var value = BitConverter.ToUInt32(data, x);
        for (var b = 0; b < 4; b++)
          if (value == bits[b]) counts[b]++;
      }
      if (counts[0] == 0) continue;
      var key = string.Join(", ", counts);
      histogram[key] = histogram.GetValueOrDefault(key) + 1;
    }
  }

  private static void ScanDxbc(byte[] data, HashSet<uint> radii, Dictionary<float, int> scalars, Dictionary<string, int> tuples, string? dumpName = null)
  {
    for (var i = 0; i + 36 <= data.Length; i++)
    {
      if (data[i] != 'D' || data[i + 1] != 'X' || data[i + 2] != 'B' || data[i + 3] != 'C') continue;
      var total = BitConverter.ToInt32(data, i + 24);
      var chunks = BitConverter.ToInt32(data, i + 28);
      if (total < 36 || i + total > data.Length || chunks < 1 || chunks > 64) continue;
      for (var c = 0; c < chunks; c++)
      {
        var chunk = i + BitConverter.ToInt32(data, i + 32 + 4 * c);
        var fourCc = BitConverter.ToInt32(data, chunk);
        if (fourCc != 0x52444853 && fourCc != 0x58454853) continue;
        var tokens = BitConverter.ToInt32(data, chunk + 4) / 4;
        var start = chunk + 8;
        uint T(int t) => BitConverter.ToUInt32(data, start + 4 * t);
        float F(int t) => BitConverter.UInt32BitsToSingle(T(t));
        if (Whole)
        {
          var ring = false;
          for (var t = 0; t < tokens && !ring; t++) ring = radii.Contains(T(t));
          if (!ring) continue;
          Containers++;
          for (var k = 0; k + 1 < tokens; k++)
            if (T(k) == 0x4001)
            {
              var v = F(k + 1);
              scalars[v] = scalars.GetValueOrDefault(v) + 1;
            }
          continue;
        }
        for (var t = 0; t < tokens; t++)
        {
          if (!radii.Contains(T(t))) continue;
          if (dumpName != null && Dumped < 4)
          {
            Dumped++;
            Console.WriteLine($"-- {dumpName} radius at token {t}");
            Console.WriteLine(string.Join(" ", Enumerable.Range(Math.Max(0, t - 70), Math.Min(t, 70) + 3).Select(n => T(n) < 0x100000 ? $"{T(n):x}" : F(n).ToString(System.Globalization.CultureInfo.InvariantCulture))));
          }
          for (var k = Math.Max(0, t - 60); k < Math.Min(tokens, t + 60); k++)
          {
            if (T(k) == 0x4001 && k + 1 < tokens)
            {
              var v = F(k + 1);
              scalars[v] = scalars.GetValueOrDefault(v) + 1;
            }
            else if (T(k) == 0x4002 && k + 4 < tokens)
            {
              var key = string.Join(", ", Enumerable.Range(1, 4).Select(n => F(k + n).ToString(System.Globalization.CultureInfo.InvariantCulture)));
              tuples[key] = tuples.GetValueOrDefault(key) + 1;
            }
          }
          t += 60;
        }
      }
      i += total - 1;
    }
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

  // Each patched frequency lane must replace one 20 and nothing else.
  private static void Frequency(string bundles)
  {
    var rings = PoleRings.FromFractions(10000f, new PoleFraction(1.2f, 0.4f, 0.01f, 12f), new PoleFraction(1.2f, 0.4f, 0.01f, 30f));
    foreach (var name in new[] { "b7b69eaf", "eb7a4308" })
    {
      var targets = PoleShaderTargets.All.Where(t => t.Bundle == name).ToList();
      var names = targets.Select(t => t.Name).ToList();
      var source = Path.Combine(bundles, name);
      var output = Path.Combine(Path.GetTempPath(), $"poleshader-{Guid.NewGuid():N}.bundle");
      try
      {
        var result = ShaderBundlePatcher.Patch(source, output, rings, targets, ShaderBundlePatcher.Direct3D);
        var lanes = result.Shaders.Values.Sum(s => s.Frequencies);
        var removed = CountBits(source, names, 20f) - CountBits(output, names, 20f);
        Console.WriteLine($"     {name}: {CountBits(source, names, 20f)} twenties in the programs, {lanes} patched");
        Check($"Frequency {name}: patched lanes match the 20s removed", lanes > 0 && removed == lanes, $"patched {lanes}, removed {removed}");
        Check($"Frequency {name}: new values are in the programs", CountBits(output, names, 12f) > CountBits(source, names, 12f) && (name == "b7b69eaf" || CountBits(output, names, 30f) > CountBits(source, names, 30f)));
        var failures = Verify(output, ShaderBundlePatcher.Direct3D, rings);
        Check($"Frequency {name}: checksums valid", failures.Count == 0, string.Join("; ", failures));
      }
      catch (Exception e)
      {
        Check($"Frequency {name}", false, e.Message);
      }
      finally
      {
        try { File.Delete(output); } catch (IOException) { }
      }
    }
  }

  // How many times a float appears in the Direct3D programs of the named shaders.
  private static int CountBits(string path, List<string> names, float value)
  {
    var bits = PoleLiterals.Bits(value);
    var total = 0;
    var manager = new AssetsManager();
    try
    {
      var bundle = manager.LoadBundleFile(path, false);
      var instance = manager.LoadAssetsFileFromBundle(bundle, 0, false);
      foreach (var info in instance.file.GetAssetsOfType(AssetClassID.Shader))
      {
        var shader = manager.GetBaseField(instance, info);
        var nameField = shader["m_ParsedForm"]["m_Name"];
        if (!names.Contains((nameField.IsDummy ? shader["m_Name"] : nameField).AsString)) continue;
        var platforms = shader["platforms"]["Array"].Children.Select(c => c.AsUInt).ToList();
        var blob = shader["compressedBlob"]["Array"].AsByteArray;
        for (var p = 0; p < platforms.Count; p++)
        {
          if (platforms[p] != ShaderBundlePatcher.Direct3D) continue;
          var count = shader["offsets"]["Array"][p]["Array"].Children.Count;
          for (var k = 0; k < count; k++)
          {
            var offset = shader["offsets"]["Array"][p]["Array"][k].AsUInt;
            var length = shader["compressedLengths"]["Array"][p]["Array"][k].AsUInt;
            var size = shader["decompressedLengths"]["Array"][p]["Array"][k].AsUInt;
            var stored = new byte[length];
            Array.Copy(blob, offset, stored, 0, length);
            var data = length == size ? stored : LZ4Codec.Decode32(stored, 0, stored.Length, (int)size);
            for (var i = 0; i + 4 <= data.Length; i++)
              if (BitConverter.ToUInt32(data, i) == bits) total++;
          }
        }
      }
    }
    finally
    {
      manager.UnloadAll();
    }
    return total;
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
      string Marker() => File.ReadAllText(Directory.GetFiles(cache, "*.failed")[0]);
      PoleShaderCache.Build(fake, cache, rings, false, ShaderBundlePatcher.Direct3D, "1", out _);
      Check("Unreadable bundle writes a marker", Directory.Exists(cache) && Directory.GetFiles(cache, "*.failed").Length == 1);
      var file = Directory.GetFiles(cache, "*.failed")[0];
      File.WriteAllText(file, "1\nsentinel");
      PoleShaderCache.Build(fake, cache, rings, false, ShaderBundlePatcher.Direct3D, "1", out _);
      Check("Marker stops a retry for the same version", Marker() == "1\nsentinel");
      PoleShaderCache.Build(fake, cache, rings, false, ShaderBundlePatcher.Direct3D, "2", out _);
      Check("A new version retries", Marker().StartsWith("2\n", StringComparison.Ordinal));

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
