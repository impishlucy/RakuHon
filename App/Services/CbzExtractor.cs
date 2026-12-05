using ICSharpCode.SharpZipLib.Zip;

namespace RakuHon;

public static class CbzExtractor
{
    public static async Task ExtractAsync(string cbzPath, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory))
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
        
        Directory.CreateDirectory(outputDirectory);
        
        await Task.Run(() =>
        {
            using var fileStream = File.OpenRead(cbzPath);
            using var zipFile = new ZipFile(fileStream);
            
            foreach (ZipEntry entry in zipFile)
            {
                if (!entry.IsFile)
                {
                    continue;
                }
                
                if (entry.Name.StartsWith("__MACOSX") || entry.Name.StartsWith("."))
                {
                    continue;
                }
                
                var entryFileName = Path.GetFileName(entry.Name);
                if (string.IsNullOrWhiteSpace(entryFileName))
                {
                    continue;
                }
                
                var outputPath = Path.Combine(outputDirectory, entryFileName);
                
                using var zipStream = zipFile.GetInputStream(entry);
                using var outputStream = File.Create(outputPath);
                
                zipStream.CopyTo(outputStream);
            }
        });
    }
}