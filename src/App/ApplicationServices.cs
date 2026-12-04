using Microsoft.Win32;

namespace HardwareIdentityLab;

public interface IProfileGenerator
{
    Identity Generate(string label);
}

public interface IProfileStore
{
    void Save(string path, Identity profile);
    Identity Load(string path);
}

public interface IFileDialogService
{
    string? SelectSavePath();
    string? SelectOpenPath();
}

public interface ICooperatingTestClient
{
    string Describe(Identity profile);
}

public sealed class ProfileGenerator : IProfileGenerator
{
    public Identity Generate(string label) => Profiles.Generate(label);
}

public sealed class ProfileStore : IProfileStore
{
    public void Save(string path, Identity profile) => Profiles.Save(path, profile);
    public Identity Load(string path) => Profiles.Load(path);
}

public sealed class WpfFileDialogService : IFileDialogService
{
    public string? SelectSavePath()
    {
        var dialog = new SaveFileDialog { Filter = "JSON|*.json", DefaultExt = ".json" };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? SelectOpenPath()
    {
        var dialog = new OpenFileDialog { Filter = "JSON|*.json" };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}

public sealed class InProcessTestClient : ICooperatingTestClient
{
    public string Describe(Identity profile) => TestClient.Describe(new SyntheticProvider(profile));
}
