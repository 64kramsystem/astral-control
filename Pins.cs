using System;
using System.Runtime.InteropServices;

namespace AstralControl;

// Read-only access to the Astral's IT8915FN. The public DDC API cannot read this bus.
internal sealed unsafe class Pins : IDisposable
{
    public uint Bus;
    private IntPtr handle;
    private ReadEx read;
    private bool initialized;

    [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", ExactSpelling = true)]
    private static extern IntPtr Query(uint id);

    private delegate int DriverCall();
    private delegate int Enumerate([Out] IntPtr[] devices, out int count);
    private delegate int GetBus(IntPtr device, out uint bus);
    private delegate int ReadEx(IntPtr device, ref I2cInfo info, ref uint status);

    [StructLayout(LayoutKind.Sequential)]
    private struct I2cInfo
    {
        public uint Version, DisplayMask;
        public byte Ddc, Address;
        public byte* Register;
        public uint RegisterSize;
        public byte* Data;
        public uint Size, Speed, SpeedKhz;
        public byte Port;
        public uint PortSet;
    }

    private static T Function<T>(uint id) where T : Delegate
    {
        var address = Query(id);
        if (address == IntPtr.Zero) throw new InvalidOperationException($"NVAPI function {id:X8} unavailable.");
        return Marshal.GetDelegateForFunctionPointer<T>(address);
    }

    private void Connect()
    {
        if (!initialized)
        {
            if (Function<DriverCall>(0x0150E828)() != 0)
                throw new InvalidOperationException("NVAPI initialization failed.");
            initialized = true;
        }

        read = Function<ReadEx>(0x4D7B0709);
        var getBus = Function<GetBus>(0x1BE0B8E5);
        var devices = new IntPtr[64];
        if (Function<Enumerate>(0xE5AC921F)(devices, out int count) == 0)
            for (int i = 0; i < count; i++)
                if (getBus(devices[i], out uint bus) == 0 && bus == Bus)
                {
                    handle = devices[i];
                    return;
                }
        throw new InvalidOperationException("Cannot find the Astral on NVAPI.");
    }

    public decimal[] Read()
    {
        if (handle == IntPtr.Zero) Connect();
        if (sizeof(I2cInfo) != 64) throw new InvalidOperationException("Unexpected NVAPI layout.");
        byte register = 0x80;
        byte* data = stackalloc byte[24];
        for (int i = 0; i < 24; i++) data[i] = 0xff;
        var info = new I2cInfo
        {
            Version = 0x30040, Address = 0x2B << 1, Register = &register, RegisterSize = 1,
            Data = data, Size = 24, Speed = 0xffff, SpeedKhz = 4, Port = 1, PortSet = 1
        };
        uint status = 0;
        int result = read(handle, ref info, ref status);
        if (result != 0)
        {
            handle = IntPtr.Zero;
            throw new InvalidOperationException($"Pin read failed (NVAPI {result}).");
        }

        // Each big-endian pair is mV, mA. Sensor order is 6..1, as is the
        // socket viewed from the cable with the latch up. See README.
        var amps = new decimal[6];
        for (int i = 0; i < 6; i++)
        {
            byte* p = data + 4 * i;
            int mv = p[0] * 256 + p[1];
            int ma = p[2] * 256 + p[3];
            if (mv < 8000 || mv > 16000 || ma == 0xffff)
                throw new InvalidOperationException("Invalid pin sensor data.");
            amps[i] = ma / 1000m;
        }
        return amps;
    }

    public void Dispose()
    {
        if (initialized) Function<DriverCall>(0xD22BDD7E)();
    }
}
