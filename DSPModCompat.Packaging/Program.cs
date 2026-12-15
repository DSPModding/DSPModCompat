using System;
using System.IO;
using System.IO.Compression;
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
            var output = Path.Combine(folder.FullName, $"DSPModding-DSPModCompat-{version}.zip");
            var temp = output + ".tmp";
            try
            {
                using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
                {
                    foreach (string file in new[] { "manifest.json", "README.md", "icon.png" })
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

    private sealed class Manifest
    {
        public string? name { get; set; }
        public string? version_number { get; set; }
    }
}
