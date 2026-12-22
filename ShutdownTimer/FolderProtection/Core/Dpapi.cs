using System;
using System.Runtime.InteropServices;

namespace FolderGuard.Core;

/// <summary>
/// DPAPI（当前用户）保护/解除保护。用于保护 AES 密钥本身，密钥明文不落盘。
/// </summary>
internal static class Dpapi
{
    private const uint CryptProtectUiForbidden = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn, string? szDataDescr, ref DataBlob pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, uint dwFlags, out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn, IntPtr ppszDataDescr, ref DataBlob pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, uint dwFlags, out DataBlob pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    public static byte[]? Protect(byte[] data)
    {
        if (data is null || data.Length == 0) return null;
        var input = new DataBlob { cbData = data.Length, pbData = Marshal.AllocHGlobal(data.Length) };
        try
        {
            Marshal.Copy(data, 0, input.pbData, data.Length);
            var entropy = new DataBlob();
            if (!CryptProtectData(ref input, "FolderGuard.AesKey", ref entropy,
                    IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out DataBlob output))
            {
                return null;
            }
            try
            {
                byte[] result = new byte[output.cbData];
                Marshal.Copy(output.pbData, result, 0, output.cbData);
                return result;
            }
            finally
            {
                LocalFree(output.pbData);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(input.pbData);
        }
    }

    public static byte[]? Unprotect(byte[] data)
    {
        if (data is null || data.Length == 0) return null;
        var input = new DataBlob { cbData = data.Length, pbData = Marshal.AllocHGlobal(data.Length) };
        try
        {
            Marshal.Copy(data, 0, input.pbData, data.Length);
            var entropy = new DataBlob();
            if (!CryptUnprotectData(ref input, IntPtr.Zero, ref entropy,
                    IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out DataBlob output))
            {
                return null;
            }
            try
            {
                byte[] result = new byte[output.cbData];
                Marshal.Copy(output.pbData, result, 0, output.cbData);
                return result;
            }
            finally
            {
                LocalFree(output.pbData);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(input.pbData);
        }
    }
}
