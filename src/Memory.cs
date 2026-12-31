using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;

namespace WarpSpeedChic
{
    struct MemoryUse
    {
        public long Ram;
        public long Vram;
    }

    // All figures are in bytes.
    static class Memory
    {
        public static long FreeRam()
        {
            var status = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            GlobalMemoryStatusEx(ref status);
            return (long)status.AvailablePhysical;
        }

        // Null when the PC has no dedicated VRAM or Windows gives no reading for it.
        public static long? FreeVram()
        {
            try
            {
                var used = new Dictionary<string, long>();
                foreach (var row in Query(Cimv2, "SELECT Name, DedicatedUsage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUAdapterMemory"))
                {
                    // luid_0x00000000_0x0000EC79_phys_0
                    var parts = ((string)row["Name"]).Split('_');
                    var luid = parts[1] + "_" + parts[2];
                    long sum;
                    used.TryGetValue(luid, out sum);
                    used[luid] = sum + Convert.ToInt64(row["DedicatedUsage"]);
                }
                return PickAdapter(AdapterSizes(), used);
            }
            catch (COMException) { return null; }
        }

        // Integrated graphics set aside a little memory of their own, but games run in normal RAM.
        const long IntegratedLimit = 512L << 20;

        // Virtual displays can list the same card twice; only the real one has a usage reading.
        public static long? PickAdapter(Dictionary<string, long> sizes, Dictionary<string, long> used)
        {
            var best = sizes.Where(s => s.Value > IntegratedLimit && used.ContainsKey(s.Key)).OrderByDescending(s => s.Value).ToList();
            if (best.Count == 0) return null;
            return Math.Max(0, best[0].Value - used[best[0].Key]);
        }

        public static Dictionary<int, MemoryUse> PerProcess()
        {
            var result = new Dictionary<int, MemoryUse>();
            var webParents = new Dictionary<int, int>();
            foreach (var row in Query(Cimv2, "SELECT Name, IDProcess, CreatingProcessID, WorkingSetPrivate FROM Win32_PerfRawData_PerfProc_Process"))
            {
                var id = Convert.ToInt32(row["IDProcess"]);
                result[id] = new MemoryUse { Ram = Convert.ToInt64(row["WorkingSetPrivate"]) };
                // msedgewebview2#3
                if (((string)row["Name"]).Split('#')[0].Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase))
                    webParents[id] = Convert.ToInt32(row["CreatingProcessID"]);
            }
            foreach (var row in Query(Cimv2, "SELECT Name, DedicatedUsage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUProcessMemory"))
            {
                // pid_1234_luid_0x00000000_0x0000EC79_phys_0
                var id = int.Parse(((string)row["Name"]).Split('_')[1]);
                MemoryUse use;
                result.TryGetValue(id, out use);
                use.Vram += Convert.ToInt64(row["DedicatedUsage"]);
                result[id] = use;
            }
            CreditOwners(result, webParents);
            return result;
        }

        // Many apps draw their window with Edge's web component. It has no row of its own, so like Task Manager
        // we count it with the app that started it. The parents are those of the web components only.
        public static void CreditOwners(Dictionary<int, MemoryUse> memory, Dictionary<int, int> parents)
        {
            foreach (var id in parents.Keys)
            {
                var owner = parents[id];
                // Reused process ids could form a loop; real ones are only two or three levels deep.
                for (var depth = 0; depth < 8 && parents.ContainsKey(owner); depth++) owner = parents[owner];
                MemoryUse part, total;
                if (parents.ContainsKey(owner) || !memory.TryGetValue(id, out part) || !memory.TryGetValue(owner, out total)) continue;
                total.Ram += part.Ram;
                total.Vram += part.Vram;
                memory[owner] = total;
            }
        }

        const string Cimv2 = @"root\cimv2";

        // Empty when Windows cannot answer: "debloated" PCs may have this service or its counters turned off.
        public static List<ManagementBaseObject> Query(string scope, string wql)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(scope, wql))
                    return searcher.Get().Cast<ManagementBaseObject>().ToList();
            }
            catch (ManagementException) { }
            catch (COMException) { }
            catch (UnauthorizedAccessException) { }
            return new List<ManagementBaseObject>();
        }

        static Dictionary<string, long> AdapterSizes()
        {
            var sizes = new Dictionary<string, long>();
            var id = typeof(IDXGIFactory1).GUID;
            IDXGIFactory1 factory;
            if (CreateDXGIFactory1(ref id, out factory) != 0) return sizes;
            IDXGIAdapter1 adapter;
            for (uint i = 0; factory.EnumAdapters1(i, out adapter) == 0; i++)
            {
                AdapterDesc desc;
                if (adapter.GetDesc1(out desc) == 0)
                    sizes[string.Format("0x{0:X8}_0x{1:X8}", desc.LuidHigh, desc.LuidLow)] = (long)desc.DedicatedVideoMemory.ToUInt64();
            }
            return sizes;
        }

        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        [DllImport("dxgi.dll")]
        static extern int CreateDXGIFactory1(ref Guid id, [MarshalAs(UnmanagedType.Interface)] out IDXGIFactory1 factory);

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtended;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct AdapterDesc
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
            public uint VendorId, DeviceId, SubSysId, Revision;
            public UIntPtr DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
            public uint LuidLow;
            public int LuidHigh;
            public uint Flags;
        }

        // The numbered members only hold the places of COM methods this app does not call.
        [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDXGIFactory1
        {
            void M1(); void M2(); void M3(); void M4(); void M5(); void M6(); void M7(); void M8(); void M9();
            [PreserveSig] int EnumAdapters1(uint index, out IDXGIAdapter1 adapter);
        }

        [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDXGIAdapter1
        {
            void M1(); void M2(); void M3(); void M4(); void M5(); void M6(); void M7();
            [PreserveSig] int GetDesc1(out AdapterDesc desc);
        }
    }
}
