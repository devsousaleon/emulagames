using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

internal sealed class ProcessTree : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public uint Size, Usage, Id;
        public UIntPtr Heap;
        public uint Module, Threads, ParentId;
        public int Priority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32First(IntPtr snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint id);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle, uint timeout);

    private readonly Dictionary<uint, IntPtr> known = new Dictionary<uint, IntPtr>();
    private DateTime nextScan, emptySince;

    public ProcessTree(uint root)
    {
        Track(root);
    }

    private void Track(uint id)
    {
        known.Add(id, OpenProcess(0x00100000, false, id));
    }

    public bool Contains(uint id)
    {
        IntPtr handle;
        return known.TryGetValue(id, out handle) &&
            (handle == IntPtr.Zero || WaitForSingleObject(handle, 0) == 258);
    }

    public bool Refresh(bool sawWindow)
    {
        DateTime now = DateTime.UtcNow;
        if (now < nextScan) return true;
        nextScan = now.AddMilliseconds(300);
        IntPtr snapshot = CreateToolhelp32Snapshot(2, 0);
        if (snapshot == new IntPtr(-1)) return true;
        var parents = new Dictionary<uint, uint>();
        try {
            var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf(typeof(ProcessEntry)) };
            if (!Process32First(snapshot, ref entry)) return true;
            do {
                if (entry.Id != 0) parents[entry.Id] = entry.ParentId;
            } while (Process32Next(snapshot, ref entry));
        } finally {
            CloseHandle(snapshot);
        }

        bool added;
        do {
            added = false;
            foreach (var process in parents) {
                if (!known.ContainsKey(process.Key) && known.ContainsKey(process.Value)) {
                    Track(process.Key);
                    added = true;
                }
            }
        } while (added);

        foreach (uint id in known.Keys) {
            if (!parents.ContainsKey(id) || !Contains(id)) continue;
            emptySince = DateTime.MinValue;
            return true;
        }
        if (emptySince == DateTime.MinValue) emptySince = now;
        return now - emptySince < TimeSpan.FromSeconds(sawWindow ? 2 : 8);
    }

    public void Dispose()
    {
        foreach (IntPtr handle in known.Values) {
            if (handle != IntPtr.Zero) CloseHandle(handle);
        }
    }
}
