using System;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace DSPModCompat.Packaging;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            string configuration = args.Length == 0 ? "Debug" : args[0];
            if (args.Length > 1 || configuration is not ("Debug" or "Release"))
                throw new ArgumentException("Usage: DSPModCompat.Packaging.exe [Debug|Release]");

            var manifest = new JavaScriptSerializer().Deserialize<Manifest>(File.ReadAllText("manifest.json"));
            if (manifest.name != "DSPModCompat" || !Version.TryParse(manifest.version_number, out var version)
                || version.Build < 0 || version.Revision >= 0)
                throw new InvalidDataException("Expected DSPModCompat and an x.y.z version in manifest.json");

            var folder = Directory.CreateDirectory(Path.Combine("artifacts", "thunderstore"));
            var readme = Path.Combine(folder.FullName, "README.md");
            File.WriteAllText(readme, $"""
                # DSPModCompat

                <details open>
                <summary>简体中文</summary>

                {ReadStoreSection("README.md")}

                </details>

                <details>
                <summary>English</summary>

                {ReadStoreSection("README-EN.md")}

                </details>

                """);
            var output = Path.Combine(folder.FullName, $"DSPModding-DSPModCompat-{version}.zip");
            var temp = output + ".tmp";
            try
            {
                using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
                {
                    zip.CreateEntryFromFile(readme, "README.md");
                    foreach (string file in new[] { "manifest.json", "LICENSE", "icon.png" })
                        zip.CreateEntryFromFile(file, file);
                    foreach (string project in new[] { "DSPModCompat.Preloader", "DSPModCompat", "DSPModCompat.DspCoreBridge", "DSPModCompat.NebulaBridge" })
                    {
                        var path = Path.Combine(project, "bin", configuration, project + ".dll");
                        var destination = project == "DSPModCompat.Preloader" ? "patchers/" : "plugins/DSPModCompat/";
                        zip.CreateEntryFromFile(path, destination + project + ".dll");
                    }
                }
                if (File.Exists(output)) File.Replace(temp, output, null);
                else File.Move(temp, output);
            }
            finally { File.Delete(temp); }
            Console.WriteLine(output);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static string ReadStoreSection(string fileName)
    {
        const string start = "<!-- thunderstore:start -->";
        const string end = "<!-- thunderstore:end -->";
        var lines = File.ReadAllLines(fileName);
        var first = Array.IndexOf(lines, start);
        var last = Array.IndexOf(lines, end);
        if (first < 0 || last <= first || first != Array.LastIndexOf(lines, start) || last != Array.LastIndexOf(lines, end))
            throw new InvalidDataException($"{fileName} must contain one {start} followed by one {end}.");

        var section = string.Join(Environment.NewLine, lines, first + 1, last - first - 1).Trim();
        if (section.Length == 0)
            throw new InvalidDataException($"The Thunderstore section in {fileName} is empty.");

        var page = new Uri($"https://github.com/DSPModding/DSPModCompat/blob/main/{fileName}");
        return Regex.Replace(section, @"(\[[^\]\r\n]+\]\()([^\s()]+)\)", match =>
        {
            var target = match.Groups[2].Value;
            if (Uri.TryCreate(target, UriKind.Absolute, out _) || target.StartsWith("/", StringComparison.Ordinal))
                return match.Value;

            return match.Groups[1].Value + new Uri(page, target).AbsoluteUri + ")";
        });
    }

    private sealed class Manifest
    {
        public string? name { get; set; }
        public string? version_number { get; set; }
    }
}
