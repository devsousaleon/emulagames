using System;
using System.Runtime.InteropServices;
using System.Threading;

// The buttons of the controller use the shortcuts of the emulators, which only exist on the keyboard.
internal sealed partial class WindowBridge
{
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyInput {
        public uint Type;
        public KeyData Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyData {
        public ushort Key, Scan;
        public uint Flags, Time;
        public IntPtr Extra;
        // The other kinds of input are larger, and Windows checks the size.
        private readonly uint padding1, padding2;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, KeyInput[] inputs, int size);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, WindowCallback callback, IntPtr unused);

    private const uint KeyDown = 0x0100, SystemKeyDown = 0x0104, KeyRelease = 2;
    private const int FirstFunctionKey = 0x70, KeyTime = 90;

    private void PressFunctionKey(int number)
    {
        if (number < 1 || number > 12) return;
        var key = (ushort)(FirstFunctionKey + number - 1);
        var scan = (ushort)MapVirtualKey(key, 0);
        if (console == "snes") {
            // ares reads the keyboard itself, so a message to its window has no effect.
            var input = new KeyInput { Type = 1, Data = new KeyData { Key = key, Scan = scan } };
            SendInput(1, new[] { input }, Marshal.SizeOf(typeof(KeyInput)));
            Thread.Sleep(KeyTime);
            input.Data.Flags = KeyRelease;
            SendInput(1, new[] { input }, Marshal.SizeOf(typeof(KeyInput)));
            return;
        }
        // The window with the image is inside the main one. A message reaches it even when EmulaGames has the keyboard.
        IntPtr target = active.Handle;
        EnumChildWindows(active.Handle, (hwnd, unused) => {
            Box size;
            if (IsWindowVisible(hwnd) && GetWindowRect(hwnd, out size) && size.Width >= 200) target = hwnd;
            return true;
        }, IntPtr.Zero);
        // F10 opens the menus of Windows, so it has its own message.
        uint message = number == 10 ? SystemKeyDown : KeyDown;
        PostMessage(target, message, new IntPtr(key), new IntPtr(1 | scan << 16));
        Thread.Sleep(KeyTime);
        PostMessage(target, message + 1, new IntPtr(key), new IntPtr(unchecked((int)(1u | (uint)scan << 16 | 0xC0000000))));
    }
}
