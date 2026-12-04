using System.Management;
namespace HardwareIdentityLab;
public sealed class WindowsInventory : IIdentityProvider {
 static string Query(string query,string field) {
  try { using var search=new ManagementObjectSearcher(query); using var results=search.Get(); foreach(ManagementObject item in results) { using(item) { var value=item[field]?.ToString()?.Trim(); if(!string.IsNullOrWhiteSpace(value)) return value; } } } catch(ManagementException) {} catch(UnauthorizedAccessException) {} return "Unavailable";
 }
 public Identity Read()=>new("Local inventory",Query("SELECT UUID FROM Win32_ComputerSystemProduct","UUID"),Query("SELECT SerialNumber FROM Win32_BaseBoard","SerialNumber"),Query("SELECT SerialNumber FROM Win32_DiskDrive","SerialNumber"),false);
}
