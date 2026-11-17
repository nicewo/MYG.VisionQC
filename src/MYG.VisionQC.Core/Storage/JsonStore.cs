using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MYG.VisionQC.Core.Models;

namespace MYG.VisionQC.Core.Storage;

/// <summary>Generic JSON file access: indented, enums as strings, atomic writes.</summary>
public static class JsonStore
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    /// <summary>Loads the file at <paramref name="path"/>; returns new T() when the file does not exist.</summary>
    public static T Load<T>(string path) where T : new()
    {
        if (!File.Exists(path))
            return new T();

        string json = File.ReadAllText(path, Encoding.UTF8);
        return JsonSerializer.Deserialize<T>(json, Options) ?? new T();
    }

    /// <summary>Saves <paramref name="obj"/> via temp file + move, so a crash never leaves a half-written file.</summary>
    public static void Save<T>(string path, T obj)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        string json = JsonSerializer.Serialize(obj, Options);
        string tempPath = path + ".tmp";
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, path, overwrite: true);
    }
}

/// <summary>Recipe files: recipes/&lt;name&gt;.json.</summary>
public class RecipeStore
{
    public const string DefaultFolder = "recipes";
    private const string Extension = ".json";

    private readonly string _folder;

    public RecipeStore(string folder = DefaultFolder)
    {
        _folder = folder;
    }

    /// <summary>Recipe names (file names without extension), sorted.</summary>
    public IReadOnlyList<string> List()
    {
        if (!Directory.Exists(_folder))
            return Array.Empty<string>();

        return Directory.EnumerateFiles(_folder, "*" + Extension)
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => !string.IsNullOrEmpty(n))
            .Select(n => n!)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Loads a recipe by name; returns an empty recipe if the file does not exist.</summary>
    public Recipe Load(string name)
    {
        var recipe = JsonStore.Load<Recipe>(PathFor(name));
        if (string.IsNullOrEmpty(recipe.Name))
            recipe.Name = name;
        return recipe;
    }

    /// <summary>Saves the recipe as <c>&lt;folder&gt;/&lt;recipe.Name&gt;.json</c>.</summary>
    public void Save(Recipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        JsonStore.Save(PathFor(recipe.Name), recipe);
    }

    /// <summary>Copies recipe <paramref name="from"/> to <paramref name="to"/>, renaming it.</summary>
    public void Copy(string from, string to)
    {
        string source = PathFor(from);
        if (!File.Exists(source))
            throw new FileNotFoundException($"Recipe not found: {from}", source);

        if (File.Exists(PathFor(to)))
            throw new IOException($"Recipe already exists: {to}");

        var recipe = JsonStore.Load<Recipe>(source);
        recipe.Name = to;
        JsonStore.Save(PathFor(to), recipe);
    }

    private string PathFor(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException($"Invalid recipe name: '{name}'", nameof(name));

        return Path.Combine(_folder, name + Extension);
    }
}

/// <summary>SHA256 password hashing (hex, lowercase).</summary>
public static class PasswordHasher
{
    public static string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool Verify(string password, string hash)
    {
        if (password is null || string.IsNullOrEmpty(hash))
            return false;

        byte[] computed = Encoding.ASCII.GetBytes(Hash(password));
        byte[] expected = Encoding.ASCII.GetBytes(hash.ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(computed, expected);
    }
}
