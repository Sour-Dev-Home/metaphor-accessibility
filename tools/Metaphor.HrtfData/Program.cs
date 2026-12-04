using Metaphor.HrtfData;

// Writes data/hrtf/mit-kemar-diffuse.hrtf (#834, ADR 0032) from the MIT KEMAR diffuse-field archive, checked against
// its pinned SHA-256. Download it first (HrtfFile.ArchiveUrl), then from the repository root:
// dotnet run --project tools/Metaphor.HrtfData -c Release -v q -- <path to diffuse.zip>
if (args.Length != 1)
{
    Console.Error.WriteLine($"usage: Metaphor.HrtfData <diffuse.zip from {HrtfFile.ArchiveUrl}>");
    return 2;
}
var measured = HrtfFile.Read(File.ReadAllBytes(args[0]));
var path = Path.Combine(Environment.CurrentDirectory, HrtfFile.RelativePath);
Directory.CreateDirectory(Path.GetDirectoryName(path)!);
File.WriteAllBytes(path, HrtfFile.Write(measured));
Console.WriteLine($"wrote {measured.Count} directions to {HrtfFile.RelativePath}");
return 0;
