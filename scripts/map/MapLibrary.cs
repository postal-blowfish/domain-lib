using System;
using System.Collections.Generic;
using System.Linq;
using Domain.Map;
using Godot;

namespace DomainLib.Map;

/// <summary>Where a map file lives.</summary>
public enum MapSource
{
    /// <summary>The player's maps folder (user://maps/): saved, renamed, duplicated and deleted freely.</summary>
    User,
    /// <summary>Shipped with the game (res://data/maps/): read-only starters. Saving one writes a copy to the user folder.</summary>
    BuiltIn,
    /// <summary>A file opened from anywhere else on disk: saved back in place.</summary>
    External,
}

public sealed record MapEntry(string Path, string Name, MapSource Source);

/// <summary>
/// The map files the game knows about, and saving, renaming, duplicating and deleting them.
/// <list type="bullet">
/// <item>Player maps live in user://maps/, so saving works in an exported game (res:// is read-only there).</item>
/// <item>Built-in maps in res://data/maps/ are starters. Saving an edited built-in writes a copy with the same
/// file name into the user folder, and that copy is used in place of the built-in from then on.</item>
/// <item>A map file anywhere on disk can be opened; saving it writes it back where it is.</item>
/// </list>
/// A map's image sits next to its map file; copies and new maps bring their image into the user folder.
/// </summary>
public static class MapLibrary
{
    public const string UserFolder = "user://maps/";
    public const string BuiltInFolder = "res://data/maps/";
    public const string StarterMap = BuiltInFolder + "arena_floor" + MapFileNames.Extension;

    public static MapSource SourceOf(string path) =>
        path.StartsWith(UserFolder, StringComparison.Ordinal) ? MapSource.User
        : path.StartsWith("res://", StringComparison.Ordinal) ? MapSource.BuiltIn
        : MapSource.External;

    /// <summary>The file name without folder or ".map.json".</summary>
    public static string SlugOf(string path)
    {
        string file = path[(path.Replace('\\', '/').LastIndexOf('/') + 1)..];
        return file.EndsWith(MapFileNames.Extension, StringComparison.OrdinalIgnoreCase)
            ? file[..^MapFileNames.Extension.Length]
            : file;
    }

    public static string FolderOf(string path)
    {
        string p = path.Replace('\\', '/');
        return p[..(p.LastIndexOf('/') + 1)];
    }

    public static string UserPath(string slug) => UserFolder + slug + MapFileNames.Extension;
    private static string BuiltInPath(string slug) => BuiltInFolder + slug + MapFileNames.Extension;

    /// <summary>The map to show at start: the player's copy of the starter map if they've saved one.</summary>
    public static string StartupPath() =>
        FileAccess.FileExists(UserPath(SlugOf(StarterMap))) ? UserPath(SlugOf(StarterMap)) : StarterMap;

    /// <summary>
    /// The player's maps, then the built-in ones they haven't saved a copy of, each sorted by name.
    /// </summary>
    public static List<MapEntry> All()
    {
        var user = MapFiles(UserFolder).Select(p => Entry(p, MapSource.User)).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var shadowed = user.Select(e => SlugOf(e.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var builtIn = MapFiles(BuiltInFolder)
            .Where(p => !shadowed.Contains(SlugOf(p)))
            .Select(p => Entry(p, MapSource.BuiltIn))
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
        return [.. user, .. builtIn];
    }

    private static IEnumerable<string> MapFiles(string folder) =>
        DirAccess.DirExistsAbsolute(folder)
            ? DirAccess.GetFilesAt(folder).Where(f => f.EndsWith(MapFileNames.Extension, StringComparison.OrdinalIgnoreCase)).Select(f => folder + f)
            : [];

    private static MapEntry Entry(string path, MapSource source)
    {
        try { return new MapEntry(path, Read(path).Name, source); }
        catch (MapException) { return new MapEntry(path, SlugOf(path) + " (can't read)", source); }
    }

    /// <summary>Reads a map file from res://, user:// or an absolute path.</summary>
    public static BattleMap Read(string path)
    {
        string json = FileAccess.GetFileAsString(path);
        if (FileAccess.GetOpenError() != Error.Ok)
            throw new MapException($"Can't read {path}: {FileAccess.GetOpenError()}.");
        return BattleMap.Load(json);
    }

    // ---- Saving -------------------------------------------------------------------------------

    /// <summary>Where saving the map at this path writes: built-ins go to a copy in the user folder.</summary>
    public static string SaveTarget(string path) =>
        SourceOf(path) == MapSource.BuiltIn ? UserPath(SlugOf(path)) : path;

    /// <summary>A free path in the user folder for a new map, not shadowing a built-in either.</summary>
    public static string NewUserPath(string name) =>
        UserPath(MapFileNames.UniqueSlug(name, slug => FileAccess.FileExists(UserPath(slug)) || FileAccess.FileExists(BuiltInPath(slug))));

    /// <summary>
    /// Writes a map file. If its image isn't next to the target yet, it is brought over from
    /// <paramref name="imageSource"/> (a res://, user:// or absolute path). Throws <see cref="MapException"/>.
    /// </summary>
    public static void Write(string target, BattleMap map, string? imageSource)
    {
        string folder = FolderOf(target);
        if (DirAccess.MakeDirRecursiveAbsolute(folder) is not (Error.Ok or Error.AlreadyExists))
            throw new MapException($"Can't make the folder {folder}.");
        if (map.Image is { } image && !FileAccess.FileExists(folder + image))
        {
            if (imageSource is null) throw new MapException($"The map image {image} is missing.");
            map.Image = CopyImage(imageSource, folder, image);
        }
        using var file = FileAccess.Open(target, FileAccess.ModeFlags.Write)
            ?? throw new MapException($"Can't write {target}: {FileAccess.GetOpenError()}.");
        file.StoreString(map.ToJson());
    }

    /// <summary>
    /// Copies an image into a folder under the given file name and returns the name used. A built-in image
    /// in an exported game exists only in Godot's imported form, so then it is written out as a PNG instead.
    /// </summary>
    private static string CopyImage(string source, string folder, string name)
    {
        if (FileAccess.FileExists(source))
        {
            byte[] bytes = FileAccess.GetFileAsBytes(source);
            using var file = FileAccess.Open(folder + name, FileAccess.ModeFlags.Write)
                ?? throw new MapException($"Can't write {folder + name}: {FileAccess.GetOpenError()}.");
            file.StoreBuffer(bytes);
            return name;
        }
        var image = MapView.LoadImage(source).GetImage();
        string png = System.IO.Path.ChangeExtension(name, ".png");
        if (image.SavePng(folder + png) != Error.Ok) throw new MapException($"Can't write {folder + png}.");
        return png;
    }

    // ---- Duplicate, rename, delete ------------------------------------------------------------

    /// <summary>Copies any map into the user folder as "Name (copy)", with its image. Returns the new path.</summary>
    public static string Duplicate(string path)
    {
        var map = Read(path);
        string imageSource = map.Image is { } img ? FolderOf(path) + img : "";
        map.Name = $"{map.Name} (copy)";
        string target = NewUserPath(map.Name);
        if (map.Image is not null)
            map.Image = UniqueImageName(SlugOf(target), System.IO.Path.GetExtension(map.Image));
        Write(target, map, imageSource);
        return target;
    }

    /// <summary>
    /// Renames one of the player's maps: the name in the file, and the file name to match (when that name
    /// is free). The image keeps its file name. Returns the map's path afterwards.
    /// </summary>
    public static string Rename(string path, string newName)
    {
        RequireUser(path, "renamed");
        var map = Read(path);
        map.Name = newName;
        string slug = MapFileNames.Slug(newName);
        if (slug.Length == 0) throw new MapException("Give the map a name with at least one letter or digit.");
        string target = slug == SlugOf(path) ? path : NewUserPath(newName);
        Write(target, map, null);
        if (target != path) DirAccess.RemoveAbsolute(path);
        return target;
    }

    /// <summary>Deletes one of the player's maps, and its image unless another of their maps uses it.</summary>
    public static void Delete(string path)
    {
        RequireUser(path, "deleted");
        string? image = null;
        try { image = Read(path).Image; } catch (MapException) { }
        if (DirAccess.RemoveAbsolute(path) != Error.Ok) throw new MapException($"Can't delete {path}.");
        if (image is null) return;
        bool used = MapFiles(UserFolder).Any(p =>
        {
            try { return Read(p).Image == image; } catch (MapException) { return false; }
        });
        if (!used) DirAccess.RemoveAbsolute(UserFolder + image);
    }

    private static void RequireUser(string path, string what)
    {
        if (SourceOf(path) != MapSource.User)
            throw new MapException($"Only maps in your maps folder can be {what}. Duplicate this one first.");
    }

    /// <summary>An image file name in the user folder that no file has yet: slug.ext, slug_2.ext...</summary>
    public static string UniqueImageName(string slug, string extension)
    {
        string name = slug + extension;
        for (int n = 2; FileAccess.FileExists(UserFolder + name); n++) name = $"{slug}_{n}{extension}";
        return name;
    }
}
