using System.Text.Json;
namespace HardwareIdentityLab;
public sealed record Identity(string Label, string DeviceId, string BoardId, string DiskId, bool Synthetic);
public interface IIdentityProvider { Identity Read(); }
public sealed class SyntheticProvider : IIdentityProvider {
 private readonly Identity profile;
 public SyntheticProvider(Identity profile) { this.profile = Profiles.Valid(profile) ? profile : throw new InvalidOperationException("Valid synthetic profile required"); }
 public Identity Read() => profile;
}
public static class Profiles {
 private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
 public static Identity Generate(string label) {
  if (string.IsNullOrWhiteSpace(label) || label.Length > 100) throw new ArgumentException("Label must contain 1–100 characters.");
  return new(label, NewId(), NewId(), NewId(), true);
 }
 private static string NewId() => "LAB-" + Guid.NewGuid().ToString("N");
 public static bool Valid(Identity? p) => p is { Synthetic: true } && !string.IsNullOrWhiteSpace(p.Label) && p.Label.Length <= 100 && new[]{p.DeviceId,p.BoardId,p.DiskId}.All(x => x is not null && x.StartsWith("LAB-", StringComparison.Ordinal) && Guid.TryParseExact(x[4..], "N", out _)) && new[]{p.DeviceId,p.BoardId,p.DiskId}.Distinct(StringComparer.OrdinalIgnoreCase).Count()==3;
 public static void Save(string path, Identity p) {
  if (!Valid(p)) throw new ArgumentException("Invalid lab profile");
  File.WriteAllText(path, JsonSerializer.Serialize(p, Options));
 }
 public static Identity Load(string path) {
  using var stream = File.OpenRead(path);
  if (stream.Length > 65536) throw new InvalidDataException("Profile exceeds size limit");
  try { var p = JsonSerializer.Deserialize<Identity>(stream); return Valid(p) ? p! : throw new InvalidDataException("Invalid lab profile"); }
  catch (JsonException ex) { throw new InvalidDataException("Malformed profile JSON", ex); }
 }
}
public static class TestClient { public static string Describe(IIdentityProvider provider) { var p=provider.Read(); return $"{p.Label}: {p.DeviceId} / {p.BoardId} / {p.DiskId}"; } }
