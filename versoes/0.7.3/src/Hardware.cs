using System;
using System.Runtime.InteropServices;

namespace RadeonCity
{
    internal sealed class RadeonHardware
    {
        private const ulong GiB = 1UL << 30;
        public readonly string Name;
        public readonly ulong DedicatedVideoMemory;
        public readonly uint DeviceId;

        public RadeonHardware(string name, ulong dedicatedVideoMemory, uint deviceId = 0)
        {
            Name = name;
            DedicatedVideoMemory = dedicatedVideoMemory;
            DeviceId = deviceId;
        }

        public bool SmallCard { get { return DedicatedVideoMemory == 0 || DedicatedVideoMemory < 10 * GiB; } }
        public bool TinyCard { get { return DedicatedVideoMemory > 0 && DedicatedVideoMemory < 6 * GiB; } }
        public bool LowVram { get { return DedicatedVideoMemory > 0 && DedicatedVideoMemory < 7 * GiB; } }
        public bool EightGiBClass { get { return DedicatedVideoMemory >= 7 * GiB && DedicatedVideoMemory < 9 * GiB; } }
        public bool Rx7600Class { get { return DeviceId == 0x7480 && EightGiBClass; } }
        public bool AutoVramProtection { get { return DedicatedVideoMemory < 9 * GiB; } }
        public int? StreamBudget
        {
            get {
                if (DedicatedVideoMemory > 0 && DedicatedVideoMemory < 5 * GiB) return 1200;
                if (LowVram) return 2000;
                return SmallCard ? (int?)2800 : null;
            }
        }
        public string Label { get { return DedicatedVideoMemory == 0 ? Name : String.Format("{0} · {1:0.#} GB VRAM", Name, DedicatedVideoMemory / (double)GiB); } }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AdapterDescription
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
            public uint Vendor, Device, Subsystem, Revision;
            public UIntPtr DedicatedVideo, DedicatedSystem, SharedSystem;
            public uint LuidLow;
            public int LuidHigh;
            public uint Flags;
        }

        [DllImport("dxgi.dll", ExactSpelling = true)]
        private static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int EnumerateAdapter(IntPtr factory, uint index, out IntPtr adapter);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int DescribeAdapter(IntPtr adapter, out AdapterDescription description);

        private static IntPtr Method(IntPtr instance, int slot)
        {
            return Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size);
        }

        public static RadeonHardware Detect()
        {
            var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            IntPtr factory;
            if (CreateDXGIFactory1(ref iid, out factory) < 0) return null;
            try
            {
                // IUnknown, IDXGIObject and IDXGIFactory precede EnumAdapters1 in IDXGIFactory1.
                var enumerate = (EnumerateAdapter)Marshal.GetDelegateForFunctionPointer(Method(factory, 12), typeof(EnumerateAdapter));
                RadeonHardware detected = null;
                for (uint index = 0; ; index++)
                {
                    IntPtr adapter;
                    if (enumerate(factory, index, out adapter) < 0) return detected;
                    try
                    {
                        // IDXGIAdapter1 extends IDXGIAdapter with GetDesc1 at slot 10.
                        var describe = (DescribeAdapter)Marshal.GetDelegateForFunctionPointer(Method(adapter, 10), typeof(DescribeAdapter));
                        AdapterDescription description;
                        if (describe(adapter, out description) < 0 || description.Vendor != 0x1002 || (description.Flags & 2) != 0) continue;
                        ulong memory = description.DedicatedVideo.ToUInt64();
                        if (detected == null || memory > detected.DedicatedVideoMemory)
                            detected = new RadeonHardware(description.Name, memory, description.Device);
                    }
                    finally { Marshal.Release(adapter); }
                }
            }
            finally { Marshal.Release(factory); }
        }
    }
}
