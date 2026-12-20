using System.Runtime.InteropServices;
using System.Text;

internal static class CudaDevice
{
    // Only use the NVIDIA driver installed on the machine running the app.
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("nvcuda.dll")] static extern int cuInit(uint flags);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("nvcuda.dll")] static extern int cuDeviceGet(out int device, int ordinal);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("nvcuda.dll")] static extern int cuDeviceGetName(StringBuilder name, int length, int device);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("nvcuda.dll")] static extern int cuDeviceTotalMem_v2(out nuint bytes, int device);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("nvcuda.dll")] static extern int cuDeviceGetAttribute(out int value, int attribute, int device);

    internal static string Describe()
    {
        try
        {
            var name = new StringBuilder(256);
            if (cuInit(0) != 0 || cuDeviceGet(out var gpu, 0) != 0 ||
                cuDeviceGetName(name, name.Capacity, gpu) != 0)
                return "未检测到 CUDA 设备 · 使用 CPU";
            if (cuDeviceTotalMem_v2(out var bytes, gpu) == 0)
                name.Append($" · {bytes / 1048576:N0} MiB");
            if (cuDeviceGetAttribute(out int major, 75, gpu) == 0 &&
                cuDeviceGetAttribute(out int minor, 76, gpu) == 0)
                name.Append($" · SM {major}.{minor}");
            return name.ToString();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            return "未检测到兼容的 NVIDIA 驱动 · 使用 CPU";
        }
    }
}
