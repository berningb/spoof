using System.Windows;
using Microsoft.Win32;
using System.Text.Json;
namespace HardwareIdentityLab;
public partial class MainWindow : Window {
 Identity? profile;
 public MainWindow()=>InitializeComponent();
 void ShowIdentity(Identity p)=>Output.Text=JsonSerializer.Serialize(p,new JsonSerializerOptions{WriteIndented=true});
 async void InventoryClick(object sender,RoutedEventArgs e) { var button=(System.Windows.Controls.Button)sender; button.IsEnabled=false; try { Status.Text="Reading local inventory..."; ShowIdentity(await Task.Run(()=>new WindowsInventory().Read())); Status.Text="Read-only inventory; selected lab profile unchanged."; } catch(Exception ex){Status.Text=ex.Message;} finally{button.IsEnabled=true;} }
 void GenerateClick(object sender,RoutedEventArgs e){profile=Profiles.Generate("Lab profile");ShowIdentity(profile);Status.Text="Synthetic profile selected.";}
 void SaveClick(object sender,RoutedEventArgs e){try{if(profile is null){Status.Text="Generate or load a profile first.";return;}var d=new SaveFileDialog{Filter="JSON|*.json",DefaultExt=".json"};if(d.ShowDialog()==true){Profiles.Save(d.FileName,profile);Status.Text="Synthetic profile saved.";}}catch(Exception ex){Status.Text=ex.Message;}}
 void LoadClick(object sender,RoutedEventArgs e){try{var d=new OpenFileDialog{Filter="JSON|*.json"};if(d.ShowDialog()==true){profile=Profiles.Load(d.FileName);ShowIdentity(profile);Status.Text="Synthetic profile loaded.";}}catch(Exception ex){Status.Text=ex.Message;}}
 void TestClick(object sender,RoutedEventArgs e){if(profile is null){Status.Text="Generate or load a profile first.";return;}Output.Text=TestClient.Describe(new SyntheticProvider(profile));Status.Text="Cooperating in-process test client only.";}
}
