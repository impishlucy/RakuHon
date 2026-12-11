using System;
using System.IO;
using System.Threading.Tasks;
using ICSharpCode.SharpZipLib.Zip;

namespace RakuHon;

/// <summary>
/// Provides functionality for extracting supported image files from CBZ archives.
/// </summary>
public static class CbzExtractor
{
    /// <summary>
    /// Asynchronously extracts supported image files from a CBZ archive into the specified output directory.
    /// </summary>
    /// <param name="cbzPath">The path to the CBZ archive to extract.</param>
    /// <param name="outputDirectory">The directory where extracted image files will be written.</param>
    /// <returns>A task that represents the asynchronous extraction operation.</returns>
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
                
                // New: Only extract valid image files
                var extension = Path.GetExtension(entry.Name);
                
                if (!extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
                    !extension.Equals(".png", StringComparison.OrdinalIgnoreCase) &&
                    !extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) &&
                    !extension.Equals(".webp", StringComparison.OrdinalIgnoreCase))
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