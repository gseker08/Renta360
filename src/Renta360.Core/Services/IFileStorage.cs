namespace Renta360.Core.Services;

/// <summary>Fotoğraf ve imza dosyalarının saklandığı yer (yerel disk, Azure Blob vb.).</summary>
public interface IFileStorage
{
    Task<string> SaveAsync(string folder, string fileName, Stream content, CancellationToken ct = default);
    Stream? OpenRead(string path);
    void Delete(string path);
}

public class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(string root)
    {
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveAsync(string folder, string fileName, Stream content, CancellationToken ct = default)
    {
        var safeFolder = string.Join('/', folder.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Sanitize));
        var relative = $"{safeFolder}/{Sanitize(fileName)}";
        var full = Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var fs = File.Create(full);
        await content.CopyToAsync(fs, ct);
        return relative;
    }

    public Stream? OpenRead(string path)
    {
        var full = Resolve(path);
        return File.Exists(full) ? File.OpenRead(full) : null;
    }

    public void Delete(string path)
    {
        var full = Resolve(path);
        if (File.Exists(full)) File.Delete(full);
    }

    private string Resolve(string relative)
    {
        var full = Path.GetFullPath(Path.Combine(_root, relative));
        if (!full.StartsWith(_root, StringComparison.Ordinal))
            throw new InvalidOperationException("Geçersiz dosya yolu.");
        return full;
    }

    private static string Sanitize(string name)
    {
        var invalid = Path.GetInvalidFileNameChars().Append('.').ToHashSet();
        var ext = Path.GetExtension(name);
        var stem = Path.GetFileNameWithoutExtension(name);
        var clean = new string(stem.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        if (string.IsNullOrWhiteSpace(clean)) clean = Guid.NewGuid().ToString("N");
        var cleanExt = new string(ext.Where(char.IsLetterOrDigit).ToArray());
        return cleanExt.Length > 0 ? $"{clean}.{cleanExt}" : clean;
    }
}
