using System;
using System.Runtime.InteropServices;

namespace CatLink
{
    sealed class Refused : Exception
    {
        public readonly int Code;
        public Refused(string step, int code) : base(step + " 0x" + code.ToString("X8")) { Code = code; }
    }

    static class Com
    {
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int Plain(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int Flag(IntPtr self, byte on);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int Whole(IntPtr self, int value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int Give(IntPtr self, out IntPtr result);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int Turn(IntPtr self, IntPtr a, out IntPtr result);

        public static T Method<T>(IntPtr self, int slot) where T : class
        {
            IntPtr table = Marshal.ReadIntPtr(self);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table, slot * IntPtr.Size), typeof(T));
        }

        public static void Need(int hr, string step) { if (hr < 0) throw new Refused(step, hr); }

        public static IntPtr As(IntPtr self, Guid id, string step)
        {
            IntPtr result;
            Need(Marshal.QueryInterface(self, ref id, out result), step);
            return result;
        }

        public static IntPtr TryAs(IntPtr self, Guid id)
        {
            IntPtr result;
            return self != IntPtr.Zero && Marshal.QueryInterface(self, ref id, out result) >= 0 ? result : IntPtr.Zero;
        }

        public static IntPtr Get(IntPtr self, int slot, string step)
        {
            IntPtr result;
            Need(Method<Give>(self, slot)(self, out result), step);
            return result;
        }

        public static void Free(ref IntPtr p)
        {
            if (p != IntPtr.Zero) Marshal.Release(p);
            p = IntPtr.Zero;
        }

        static readonly Guid closable = new Guid("30d5a829-7fa4-4026-83bb-d75bae4ea99e");

        public static void Close(ref IntPtr p)
        {
            IntPtr c = TryAs(p, closable);
            if (c != IntPtr.Zero) Method<Plain>(c, 6)(c);
            Free(ref c);
            Free(ref p);
        }
    }

    [ComImport, Guid("51a947f7-79cf-5a3e-a3a5-1289cfa6dfe8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFrameArrived
    {
        [PreserveSig] int Invoke(IntPtr sender, IntPtr args);
    }
}
