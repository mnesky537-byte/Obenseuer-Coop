using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using BepInEx.Configuration;
using UnityEngine;

// Mono's Boehm collector wakes up once the heap has grown by roughly a third since the last
// collection, and every one of those shows up as a multi hundred millisecond stutter. A
// "ballast" of big pointer free byte arrays raises that threshold: the collector counts them
// as heap but never scans them, so the pause itself does not get longer. The pages are handed
// straight back to Windows after allocation (MEM_RESET), so the ballast costs address space
// and not RAM. Same idea as the Cities: Skylines mod Multi-Core Simulation Boost.
internal static class Ballast
{
    private const int BlockBytes = 256 << 20;
    private const uint MemReset = 0x80000;
    private const uint PageReadWrite = 0x04;

    private static ConfigEntry<int> size;
    private static List<byte[]> blocks;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr bytes, uint type, uint protect);

    [StructLayout(LayoutKind.Sequential)]
    private class MemoryStatus
    {
        public uint Length = (uint)Marshal.SizeOf(typeof(MemoryStatus));
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus status);

    internal static void Bind(ConfigFile config)
    {
        size = config.Bind("Performance", "GcBallastMB", 0,
            "Extra heap the garbage collector counts but never scans, which makes it collect far less often. 0 = automatic (about a sixth of RAM, nothing below 12 GB). The pages are returned to Windows right away, so it does not eat RAM. Set it to 0 if the machine starts swapping.");
    }

    internal static void Start()
    {
        if (size == null || blocks != null) return;
        int requested = size.Value;
        int mb = requested > 0 ? requested : Auto();
        if (mb <= 0)
        {
            CoopLog.Log.Info("ballast: skipped, not enough RAM for a safe ballast");
            return;
        }
        Thread worker = new Thread(new ThreadStart(delegate { Build(mb); }));
        worker.IsBackground = true;
        worker.Priority = System.Threading.ThreadPriority.BelowNormal;
        worker.Name = "CoopBallast";
        worker.Start();
    }

    private static int Auto()
    {
        int ram = SystemInfo.systemMemorySize;
        if (ram <= 12288) return 0;
        int mb = Mathf.Clamp(ram / 6, 0, 8192);
        try
        {
            MemoryStatus status = new MemoryStatus();
            if (GlobalMemoryStatusEx(status)) mb = Math.Min(mb, (int)(status.AvailPageFile / 4 / (1024 * 1024)));
        }
        catch
        {
        }
        return Math.Max(0, mb) / 256 * 256;
    }

    private static void Build(int mb)
    {
        List<byte[]> fresh = new List<byte[]>();
        long before = GC.GetTotalMemory(false);
        int returned = 0;
        try
        {
            for (int i = 0; i < mb / 256; i++)
            {
                byte[] block = new byte[BlockBytes];
                fresh.Add(block);
                if (Reset(block)) returned++;
            }
        }
        catch (OutOfMemoryException)
        {
        }
        catch (Exception e)
        {
            CoopLog.Log.Error("ballast: " + e.Message);
        }
        blocks = fresh;
        CoopLog.Log.Info("ballast: " + (fresh.Count * 256) + " MB counted by the collector (pages returned to Windows "
            + returned + "/" + fresh.Count + ", heap " + (before >> 20) + " -> " + (GC.GetTotalMemory(false) >> 20) + " MB)");
    }

    private static bool Reset(byte[] block)
    {
        GCHandle handle = GCHandle.Alloc(block, GCHandleType.Pinned);
        try
        {
            long start = handle.AddrOfPinnedObject().ToInt64();
            long from = (start + 0xFFFF) & ~0xFFFFL;
            long to = (start + block.Length) & ~0xFFFFL;
            if (to <= from) return false;
            return VirtualAlloc(new IntPtr(from), new UIntPtr((ulong)(to - from)), MemReset, PageReadWrite) != IntPtr.Zero;
        }
        finally
        {
            handle.Free();
        }
    }
}
