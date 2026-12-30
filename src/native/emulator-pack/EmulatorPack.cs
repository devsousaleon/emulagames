using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

// Compresses a file with the LZMS algorithm of Windows, which the application reverses to install an emulator.
public static class EmulatorPack
{
    private const uint Lzms = 5;
    private const int BlockSize = 1;

    private static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        File.WriteAllBytes(args[1], Compress(File.ReadAllBytes(args[0])));
        return 0;
    }

    public static byte[] Compress(byte[] data)
    {
        IntPtr compressor;
        Check(CreateCompressor(Lzms, IntPtr.Zero, out compressor));
        try
        {
            // The largest block accepted finds more repetitions between the files.
            uint block = 64 * 1024 * 1024;
            Check(SetCompressorInformation(compressor, BlockSize, ref block, new IntPtr(4)));
            byte[] output = new byte[data.Length + 64 * 1024];
            IntPtr size;
            Check(Compress(compressor, data, new IntPtr(data.Length), output, new IntPtr(output.Length), out size));
            Array.Resize(ref output, size.ToInt32());
            return output;
        }
        finally { CloseCompressor(compressor); }
    }

    private static void Check(bool succeeded)
    {
        if (!succeeded) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    [DllImport("cabinet.dll", SetLastError = true)]
    private static extern bool CreateCompressor(uint algorithm, IntPtr allocation, out IntPtr compressor);

    [DllImport("cabinet.dll", SetLastError = true)]
    private static extern bool SetCompressorInformation(IntPtr compressor, int kind, ref uint value, IntPtr size);

    [DllImport("cabinet.dll", SetLastError = true)]
    private static extern bool Compress(IntPtr compressor, byte[] data, IntPtr size, byte[] output, IntPtr outputSize, out IntPtr written);

    [DllImport("cabinet.dll")]
    private static extern bool CloseCompressor(IntPtr compressor);
}
