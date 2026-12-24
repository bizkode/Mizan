using Microsoft.Win32;
using Mizan.Core.Licensing;

namespace Mizan.App.Services;

/// <summary>
/// Identifies this computer for the activation key: the Windows machine GUID (it survives program updates and user changes, and
/// changes only when Windows is installed again). When it cannot be read the computer name is used, so the program still works.
/// </summary>
public sealed class WindowsMachineId : IMachineId
{
    public string RawId { get; } = Read();

    static string Read()
    {
        try
        {
            using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using RegistryKey? key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            if (key?.GetValue("MachineGuid") is string guid && guid.Length > 0) return guid;
        }
        catch { /* no registry access: fall back below */ }
        return "name:" + Environment.MachineName;
    }
}
