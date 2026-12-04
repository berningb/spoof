using Xunit;
using HardwareIdentityLab;
public class ProfileTests {
 [Fact] public void GeneratesValidUniqueProfiles(){var a=Profiles.Generate("A");var b=Profiles.Generate("B");Assert.True(Profiles.Valid(a));Assert.NotEqual(a.DeviceId,b.DeviceId);}
 [Fact] public void RoundTrip(){var path=Path.GetTempFileName();try{var a=Profiles.Generate("A");Profiles.Save(path,a);Assert.Equal(a,Profiles.Load(path));}finally{File.Delete(path);}}
 [Fact] public void RejectsRealInventory(){var a=Profiles.Generate("A") with {Synthetic=false};Assert.False(Profiles.Valid(a));Assert.Throws<InvalidOperationException>(()=>new SyntheticProvider(a).Read());}
 [Fact] public void ClientUsesSelectedProfile(){var a=Profiles.Generate("A");Assert.Contains(a.DeviceId,TestClient.Describe(new SyntheticProvider(a)));}
 [Fact] public void RejectsMalformed(){Assert.False(Profiles.Valid(Profiles.Generate("A") with {DiskId="bad"}));}
 [Theory] [InlineData("")] [InlineData(" ")] public void RejectsBlankLabel(string label)=>Assert.Throws<ArgumentException>(()=>Profiles.Generate(label));
 [Fact] public void RejectsDuplicateIds(){var a=Profiles.Generate("A");Assert.False(Profiles.Valid(a with {DiskId=a.BoardId}));}
 [Fact] public void StableReads(){var a=Profiles.Generate("A");var p=new SyntheticProvider(a);Assert.Equal(p.Read(),p.Read());}
 [Theory] [InlineData("{")] [InlineData("{} ")] [InlineData("null")] public void RejectsBadJson(string json){var path=Path.GetTempFileName();try{File.WriteAllText(path,json);Assert.Throws<InvalidDataException>(()=>Profiles.Load(path));}finally{File.Delete(path);}}
 [Fact] public void RejectsOversizedFile(){var path=Path.GetTempFileName();try{File.WriteAllText(path,new string('x',65537));Assert.Throws<InvalidDataException>(()=>Profiles.Load(path));}finally{File.Delete(path);}}
 [Fact] public void LoadsLegacyProfileFile(){
  var path=Path.GetTempFileName();
  try{
   File.WriteAllText(path,"{\"Label\":\"Lab profile\",\"DeviceId\":\"LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\",\"BoardId\":\"LAB-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb\",\"DiskId\":\"LAB-cccccccccccccccccccccccccccccccc\",\"Synthetic\":true}");
   var profile=Profiles.Load(path);
   Assert.True(Profiles.Valid(profile));
   Assert.Equal("LAB-cccccccccccccccccccccccccccccccc", profile.DiskId);
   Assert.Equal("Lab profile: LAB-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa / LAB-bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb / LAB-cccccccccccccccccccccccccccccccc", TestClient.Describe(new SyntheticProvider(profile)));
   var saved=Path.GetTempFileName();
   try{Profiles.Save(saved, profile); Assert.Equal(profile, Profiles.Load(saved));}finally{File.Delete(saved);}
  }finally{File.Delete(path);}
 }
}
