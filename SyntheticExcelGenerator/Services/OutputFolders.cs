namespace SyntheticExcelGenerator.Services;

public sealed record FolderItem(string Name, string Path);
public sealed record FolderListing(string? Current, string? Parent, FolderItem[] Folders);

public sealed class OutputFolders(string webRoot)
{
    private static readonly string[] Names = new[] { "Exceller", "Etiketler" }
        .SelectMany(root => new[] { root, $"{root}/train", $"{root}/test", $"{root}/val" })
        .ToArray();
    public static int DirectoryCount => Names.Length;

    public void CreateDestinations(string directory)
    {
        CheckDestinations(directory);
        foreach (var name in Names)
            Validate(Directory.CreateDirectory(Path.Combine(directory, name)).FullName);
    }

    public void CheckDestinations(string directory)
    {
        foreach (string name in Names)
        {
            var child = Path.Combine(directory, name);
            if (File.Exists(child)) throw new ArgumentException($"{name} adında bir dosya var. Farklı bir klasör seçin.");
            if (Directory.Exists(child)) Validate(child);
        }
    }

    private static bool LocalDrive(DriveInfo drive) =>
        drive.DriveType is DriveType.Fixed or DriveType.Removable && drive.IsReady;

    public string Validate(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            throw new ArgumentException("Önce mevcut bir yerel klasör seçin veya tam yolunu yazın.");
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));
        if (OperatingSystem.IsWindows() && (full.Length < 3 || !char.IsAsciiLetter(full[0]) ||
            full[1] != ':' || full.AsSpan(2).Contains(':')))
            throw new ArgumentException("Yerel bir sürücü seçin.");
        if (!LocalDrive(new DriveInfo(Path.GetPathRoot(full)!)))
            throw new ArgumentException("Yerel sürücüye erişilemiyor.");
        var folder = new DirectoryInfo(full);
        if (!folder.Exists) throw new ArgumentException("Seçilen klasör bulunamadı.");
        for (var parent = folder; parent != null; parent = parent.Parent)
        {
            if (parent.FullName.Equals(Path.TrimEndingDirectorySeparator(webRoot), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Çıktı klasörü wwwroot dışında olmalı.");
            if (parent.LinkTarget != null)
                throw new ArgumentException("Kısayol yerine klasörün asıl yolunu seçin.");
        }
        return full;
    }

    public long Available(string path) => new DriveInfo(Path.GetPathRoot(path)!).AvailableFreeSpace;

    public FolderListing List(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            var locations = new List<FolderItem>();
            foreach (var (name, folder) in new[] {
                ("Masaüstü", Environment.SpecialFolder.DesktopDirectory),
                ("Belgeler", Environment.SpecialFolder.MyDocuments),
                ("Kullanıcı klasörü", Environment.SpecialFolder.UserProfile) })
            {
                string location = Environment.GetFolderPath(folder);
                if (Directory.Exists(location)) locations.Add(new(name, location));
            }
            locations.AddRange(DriveInfo.GetDrives().Where(LocalDrive).Select(d => new FolderItem(d.Name, d.Name)));
            return new(null, null, locations.ToArray());
        }
        var dir = new DirectoryInfo(Validate(path));
        var folders = dir.EnumerateDirectories("*", new EnumerationOptions {
            IgnoreInaccessible = false, AttributesToSkip = FileAttributes.System | FileAttributes.Hidden
        }).Where(d => d.LinkTarget == null && !d.FullName.Equals(webRoot, StringComparison.OrdinalIgnoreCase))
          .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
          .Select(d => new FolderItem(d.Name, d.FullName)).ToArray();
        return new(dir.FullName, dir.Parent?.FullName, folders);
    }
}
