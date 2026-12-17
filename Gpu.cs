using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace AstralControl;

internal sealed class Gpu : IDisposable
{
    private const string Dll = "nvml.dll";
    private IntPtr device;
    private bool initialized;
    private readonly Pins sensor = new();
    private readonly Stopwatch lastPinRead = new();
    private (decimal[] Amps, string Error) pins;
    private readonly Stopwatch slowing = new();
    private readonly Stopwatch lastWrite = new();
    private int applied = -1;

    // nvmlPciInfo_t, including both bus ID strings.
    [StructLayout(LayoutKind.Explicit, Size = 68)]
    private struct Pci
    {
        [FieldOffset(20)] public uint Bus;
        [FieldOffset(28)] public uint DeviceId;
        [FieldOffset(32)] public uint SubsystemId;
    }

    [DllImport(Dll)] private static extern int nvmlInit_v2();
    [DllImport(Dll)] private static extern int nvmlShutdown();
    [DllImport(Dll)] private static extern int nvmlDeviceGetCount_v2(out uint count);
    [DllImport(Dll)] private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr gpu);
    [DllImport(Dll)] private static extern int nvmlDeviceGetPciInfo_v3(IntPtr gpu, out Pci info);
    [DllImport(Dll)] private static extern int nvmlDeviceGetPowerManagementLimit(IntPtr gpu, out uint limit);
    [DllImport(Dll)] private static extern int nvmlDeviceSetPowerManagementLimit(IntPtr gpu, uint limit);
    [DllImport(Dll)] private static extern int nvmlDeviceGetTemperature(IntPtr gpu, int sensor, out int degrees);
    [DllImport(Dll)] private static extern int nvmlDeviceGetNumFans(IntPtr gpu, out uint count);
    [DllImport(Dll)] private static extern int nvmlDeviceSetFanSpeed_v2(IntPtr gpu, int fan, int percent);
    [DllImport(Dll)] private static extern int nvmlDeviceSetDefaultFanSpeed_v2(IntPtr gpu, int fan);

    private static void Check(int result, string operation)
    {
        if (result != 0) throw new InvalidOperationException($"{operation} failed (NVML {result}).");
    }

    public bool Connect()
    {
        int result = nvmlInit_v2();
        if (result == 9) return false; // NVML_ERROR_DRIVER_NOT_LOADED
        Check(result, "Driver initialization");
        initialized = true;
        Check(nvmlDeviceGetCount_v2(out uint count), "GPU detection");
        for (uint i = 0; i < count; i++)
        {
            Check(nvmlDeviceGetHandleByIndex_v2(i, out var gpu), "GPU lookup");
            Check(nvmlDeviceGetPciInfo_v3(gpu, out var pci), "PCI lookup");
            if (pci.DeviceId != 0x2B8510DE || pci.SubsystemId != 0x89E31043) continue;
            device = gpu;
            sensor.Bus = pci.Bus;
            return true;
        }
        return false;
    }

    public (decimal[] Amps, string Error) ReadPins()
    {
        if (lastPinRead.IsRunning && lastPinRead.ElapsedMilliseconds < 3000) return pins;

        lastPinRead.Restart();
        try { pins = (sensor.Read(), null); }
        catch (Exception ex) { pins = (null, ex.Message); }
        return pins;
    }

    public void SetCap(int watts)
    {
        uint limit = (uint)watts * 1000;
        Check(nvmlDeviceGetPowerManagementLimit(device, out uint current), "Reading the cap");
        if (current == limit) return;
        Check(nvmlDeviceSetPowerManagementLimit(device, limit), "Setting the cap");
        Check(nvmlDeviceGetPowerManagementLimit(device, out current), "Verifying the cap");
        if (current != limit) throw new InvalidOperationException($"Power cap remains at {current / 1000} W.");
    }

    public string UpdateFans(Settings settings)
    {
        try
        {
            Check(nvmlDeviceGetTemperature(device, 0, out int degrees), "GPU temperature");
            if (degrees <= 0 || degrees > 125) throw new InvalidOperationException("Invalid GPU temperature.");
            if (applied < 0)
            {
                Check(nvmlDeviceGetNumFans(device, out uint count), "Fan detection");
                if (count != 2) throw new InvalidOperationException($"Expected two fan channels, found {count}.");
            }

            int speed = settings.FanSpeed(degrees);
            if (speed >= applied) slowing.Reset();
            else
            {
                if (!slowing.IsRunning) slowing.Start();
                if (slowing.ElapsedMilliseconds < 5000) speed = applied;
                else slowing.Reset();
            }

            if (speed == 0)
            {
                if (applied != 0) RestoreFans();
            }
            else if (speed != applied || !lastWrite.IsRunning || lastWrite.ElapsedMilliseconds >= 15000)
            {
                // Refresh occasionally after a driver reset without writing on every poll.
                applied = speed;
                for (int i = 0; i < 2; i++)
                    Check(nvmlDeviceSetFanSpeed_v2(device, i, speed), $"Fan channel {i + 1}");
                lastWrite.Restart();
            }
            return $"{degrees} °C    Fans " + (speed == 0 ? "auto" : $"{speed}%");
        }
        catch
        {
            if (applied > 0) RestoreFans();
            throw;
        }
    }

    private void RestoreFans()
    {
        lastWrite.Reset();
        int first = nvmlDeviceSetDefaultFanSpeed_v2(device, 0);
        int second = nvmlDeviceSetDefaultFanSpeed_v2(device, 1);
        Check(first != 0 ? first : second, "Restoring automatic fans");
        slowing.Reset();
        applied = 0;
    }

    public void Dispose()
    {
        try { if (applied > 0) RestoreFans(); }
        finally
        {
            sensor.Dispose();
            if (initialized) nvmlShutdown();
        }
    }
}
