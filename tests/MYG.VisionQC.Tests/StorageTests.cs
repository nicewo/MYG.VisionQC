using MYG.VisionQC.Core.Models;
using MYG.VisionQC.Core.Storage;

namespace MYG.VisionQC.Tests;

public class StorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vqc-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Recipe_RoundTrip_KeepsRoisAndParams()
    {
        var store = new RecipeStore(Path.Combine(_dir, "recipes"));
        var recipe = new Recipe
        {
            Name = "bottle",
            Cameras = { new CameraConfig { Index = 0, Width = 1280, Height = 960, Exposure = -5 } },
            Rois =
            {
                new Roi
                {
                    Name = "cap",
                    CameraIndex = 0,
                    X = 10, Y = 20, W = 300, H = 200,
                    Function = MeasurementFunction.VerticalGapMm,
                    Threshold = 90,
                    Min = 1.5,
                    Max = 3.25,
                    StopOnFail = true,
                    Params = new Dictionary<string, string> { ["RefMm"] = "198", ["PxPerMm"] = "4.41" },
                },
                new Roi
                {
                    Name = "code",
                    CameraIndex = 0,
                    Function = MeasurementFunction.Qr,
                    Params = new Dictionary<string, string> { ["Expected"] = "ABC123" },
                },
            },
        };

        store.Save(recipe);
        Assert.Contains("bottle", store.List());

        Recipe loaded = store.Load("bottle");

        Assert.Equal("bottle", loaded.Name);
        Assert.Single(loaded.Cameras);
        Assert.Equal(1280, loaded.Cameras[0].Width);
        Assert.Equal(-5, loaded.Cameras[0].Exposure);
        Assert.Equal(2, loaded.Rois.Count);

        Roi cap = loaded.Rois[0];
        Assert.Equal("cap", cap.Name);
        Assert.Equal(MeasurementFunction.VerticalGapMm, cap.Function);
        Assert.Equal(90, cap.Threshold);
        Assert.Equal(1.5, cap.Min);
        Assert.Equal(3.25, cap.Max);
        Assert.True(cap.StopOnFail);
        Assert.Equal("198", cap.Params["RefMm"]);
        Assert.Equal("4.41", cap.Params["PxPerMm"]);

        Roi code = loaded.Rois[1];
        Assert.Equal(MeasurementFunction.Qr, code.Function);
        Assert.Equal("ABC123", code.Params["Expected"]);
        Assert.NotNull(code.Params);
    }

    [Fact]
    public void Recipe_EnumIsStoredAsString()
    {
        var store = new RecipeStore(Path.Combine(_dir, "recipes"));
        store.Save(new Recipe
        {
            Name = "enum",
            Rois = { new Roi { Name = "r", Function = MeasurementFunction.ButtonWait } },
        });

        string json = File.ReadAllText(Path.Combine(_dir, "recipes", "enum.json"));
        Assert.Contains("\"ButtonWait\"", json);
    }

    [Fact]
    public void Load_MissingRecipe_ReturnsDefaults()
    {
        var store = new RecipeStore(Path.Combine(_dir, "recipes"));

        Recipe recipe = store.Load("does-not-exist");

        Assert.Equal("does-not-exist", recipe.Name);
        Assert.Empty(recipe.Rois);
        Assert.Empty(recipe.Cameras);
    }

    [Fact]
    public void JsonStore_MissingFile_ReturnsDefaultSettings()
    {
        AppSettings settings = JsonStore.Load<AppSettings>(Path.Combine(_dir, "settings.json"));

        Assert.Equal(300, settings.Delays.PreScanMs);
        Assert.Equal(10, settings.Delays.ExternalQrTimeoutS);
        Assert.Equal("COM1", settings.Uart.Port);
        Assert.Equal(9600, settings.Uart.Baud);
        Assert.Equal("127.0.0.1", settings.Plc.Ip);
        Assert.Equal(1, settings.Plc.Slot);
        Assert.False(settings.HasAdminPassword); // optional: a new installation asks nothing
    }

    [Fact]
    public void AdminPassword_ExistingOneIsKept_AndCanBeRemoved()
    {
        string path = Path.Combine(_dir, "settings.json");
        JsonStore.Save(path, new AppSettings { AdminPasswordHash = PasswordHasher.Hash("1234") });
        AppSettings settings = JsonStore.Load<AppSettings>(path);
        Assert.True(settings.HasAdminPassword);
        Assert.True(PasswordHasher.Verify("1234", settings.AdminPasswordHash));

        settings.AdminPasswordHash = string.Empty;
        JsonStore.Save(path, settings);
        Assert.False(JsonStore.Load<AppSettings>(path).HasAdminPassword);
    }

    [Fact]
    public void Settings_RoundTrip_PreservesValues()
    {
        string path = Path.Combine(_dir, "settings.json");
        var settings = new AppSettings { Language = "en", CameraMode = CameraMode.Real };
        settings.Plc.Ip = "192.168.0.10";

        JsonStore.Save(path, settings);
        AppSettings loaded = JsonStore.Load<AppSettings>(path);

        Assert.Equal("en", loaded.Language);
        Assert.Equal(CameraMode.Real, loaded.CameraMode);
        Assert.Equal("192.168.0.10", loaded.Plc.Ip);
    }

    [Fact]
    public void RecipeStore_Copy_CreatesRenamedRecipe()
    {
        var store = new RecipeStore(Path.Combine(_dir, "recipes"));
        store.Save(new Recipe { Name = "a", Rois = { new Roi { Name = "r1" } } });

        store.Copy("a", "b");

        Recipe copy = store.Load("b");
        Assert.Equal("b", copy.Name);
        Assert.Single(copy.Rois);
        Assert.Equal("r1", copy.Rois[0].Name);
        Assert.Equal(new[] { "a", "b" }, store.List());
    }

    [Fact]
    public void RecipeStore_Copy_MissingSource_Throws()
    {
        var store = new RecipeStore(Path.Combine(_dir, "recipes"));

        Assert.Throws<FileNotFoundException>(() => store.Copy("nope", "b"));
    }

    [Fact]
    public void PasswordHasher_VerifiesCorrectPasswordOnly()
    {
        string hash = PasswordHasher.Hash("secret");

        Assert.Equal(64, hash.Length);
        Assert.True(PasswordHasher.Verify("secret", hash));
        Assert.False(PasswordHasher.Verify("Secret", hash));
    }
}
