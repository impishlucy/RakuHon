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
    
    public static async Task<List<string>> GetPageListAsync(string cbzPath)
    {
        var pages = new List<string>();
        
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
                
                var extension = Path.GetExtension(entry.Name).ToLowerInvariant();
                if (extension == ".jpg" || extension == ".jpeg" || extension == ".png")
                {
                    pages.Add(entry.Name);
                }
            }
        });
        
        pages.Sort((a, b) =>
        {
            var numA = ExtractNumber(a);
            var numB = ExtractNumber(b);
            return numA.CompareTo(numB);
        });
        
        return pages;
    }
    
    private static int ExtractNumber(string filename)
    {
        var match = System.Text.RegularExpressions.Regex.Match(Path.GetFileNameWithoutExtension(filename), @"\d+");
        return match.Success ? int.Parse(match.Value) : 0;
    }
    
    public static async Task<Stream?> GetPageStreamAsync(string cbzPath, string pageName)
    {
        return await Task.Run(() =>
        {
            var fileStream = File.OpenRead(cbzPath);
            var zipFile = new ZipFile(fileStream);
            
            var entry = zipFile.GetEntry(pageName);
            if (entry == null)
            {
                fileStream.Dispose();
                zipFile.Close();
                return null;
            }
            
            return new ZipEntryStream(zipFile, entry, fileStream);
        });
    }
}

public class ZipEntryStream : Stream
{
    private readonly ZipFile _zipFile;
    private readonly Stream _entryStream;
    private readonly Stream _fileStream;
    
    public ZipEntryStream(ZipFile zipFile, ZipEntry entry, Stream fileStream)
    {
        _zipFile = zipFile;
        _entryStream = zipFile.GetInputStream(entry);
        _fileStream = fileStream;
    }
    
    public override bool CanRead => _entryStream.CanRead;
    public override bool CanSeek => _entryStream.CanSeek;
    public override bool CanWrite => false;
    public override long Length => _entryStream.Length;
    
    public override long Position
    {
        get => _entryStream.Position;
        set => _entryStream.Position = value;
    }
    
    public override void Flush() => _entryStream.Flush();
    
    public override int Read(byte[] buffer, int offset, int count)
    {
        return _entryStream.Read(buffer, offset, count);
    }
    
    public override long Seek(long offset, SeekOrigin origin)
    {
        return _entryStream.Seek(offset, origin);
    }
    
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }
    
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
    
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _entryStream.Dispose();
            _zipFile.Close();
            _fileStream.Dispose();
        }
        
        base.Dispose(disposing);
    }
}