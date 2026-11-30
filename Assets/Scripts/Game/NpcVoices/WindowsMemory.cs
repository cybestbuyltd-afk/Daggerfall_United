// NPC Voices - asks Windows how much memory can still be committed (free RAM plus free page file), so a heavy
// voice engine is not started when it would run Windows - and the game with it - out of memory.
using System;
using System.Runtime.InteropServices;

namespace NpcVoices
{
    public static class WindowsMemory
    {
        // Reason: types are fully qualified because the merged mod file drops the using lines
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        class MemoryStatusEx
        {
            public uint dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MemoryStatusEx));
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] MemoryStatusEx buffer);

        /// <summary>Free commit in GB (what new allocations may still use), or -1 when Windows cannot be asked.</summary>
        public static double FreeCommitGB()
        {
            try
            {
                var status = new MemoryStatusEx();
                if (!GlobalMemoryStatusEx(status))
                    return -1;
                // Reason: ullAvailPageFile is the free commit charge (RAM + page file), the limit behind os error 1455
                return status.ullAvailPageFile / (1024.0 * 1024.0 * 1024.0);
            }
            catch (System.Exception)
            {
                return -1;
            }
        }
    }
}
