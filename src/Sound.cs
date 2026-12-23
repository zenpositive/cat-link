using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace CatLink
{
    [ComImport, Guid("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAgileObject { }

    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IActivateAudioInterfaceAsyncOperation
    {
        [PreserveSig] int GetActivateResult(out int result, [MarshalAs(UnmanagedType.IUnknown)] out object activated);
    }

    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IActivateAudioInterfaceCompletionHandler
    {
        [PreserveSig] int ActivateCompleted(IActivateAudioInterfaceAsyncOperation operation);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int share, uint flags, long buffer, long period, IntPtr format, IntPtr session);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int share, IntPtr format, IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long normal, out long least);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, IntPtr position, IntPtr clock);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }

    sealed class Sound
    {
        [StructLayout(LayoutKind.Sequential)] struct Activation { public int Type; public uint Process; public int Mode; }
        [StructLayout(LayoutKind.Sequential)] struct Blob { public ushort Kind, A, B, C; public int Size; public IntPtr Data; }

        [DllImport("Mmdevapi.dll", CharSet = CharSet.Unicode)]
        static extern int ActivateAudioInterfaceAsync(string device, ref Guid id, IntPtr options, IActivateAudioInterfaceCompletionHandler handler, out IActivateAudioInterfaceAsyncOperation operation);

        [ComVisible(true)]
        sealed class Done : IActivateAudioInterfaceCompletionHandler, IAgileObject
        {
            public readonly ManualResetEvent Ready = new ManualResetEvent(false);
            public int ActivateCompleted(IActivateAudioInterfaceAsyncOperation operation) { Ready.Set(); return 0; }
        }

        const int Rate = 48000, Packet = Rate / 100 * 4;
        readonly Action<string> send;
        readonly uint process;
        readonly bool allBut;
        readonly Thread thread;
        volatile bool stop;
        public volatile string Problem;

        public Sound(uint process, bool allBut, Action<string> send)
        {
            this.process = process;
            this.allBut = allBut;
            this.send = send;
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.Highest;
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        public void Stop()
        {
            stop = true;
            thread.Join(400);
        }

        void Run()
        {
            try { Capture(); }
            catch (DllNotFoundException) { Problem = "missing"; }
            catch (EntryPointNotFoundException) { Problem = "missing"; }
            catch (COMException ex) { Problem = "0x" + ex.ErrorCode.ToString("X8"); }
            catch (InvalidCastException) { Problem = "cast"; }
        }

        static void Check(int hr) { if (hr < 0) throw new COMException("audio", hr); }

        void Capture()
        {
            IntPtr options = IntPtr.Zero, blob = IntPtr.Zero, format = IntPtr.Zero;
            IAudioClient client = null;
            AutoResetEvent arrived = new AutoResetEvent(false);
            try
            {
                Activation a = new Activation();
                a.Type = 1;
                a.Process = process;
                a.Mode = allBut ? 1 : 0;
                blob = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Activation)));
                Marshal.StructureToPtr(a, blob, false);
                Blob b = new Blob();
                b.Kind = 65;
                b.Size = Marshal.SizeOf(typeof(Activation));
                b.Data = blob;
                options = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Blob)));
                Marshal.StructureToPtr(b, options, false);

                Done done = new Done();
                Guid id = typeof(IAudioClient).GUID;
                IActivateAudioInterfaceAsyncOperation operation;
                Check(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref id, options, done, out operation));
                if (!done.Ready.WaitOne(3000)) { Problem = "timeout"; return; }
                int result;
                object activated;
                Check(operation.GetActivateResult(out result, out activated));
                Check(result);
                client = (IAudioClient)activated;

                format = Marshal.AllocHGlobal(18);
                Marshal.WriteInt16(format, 0, 1);
                Marshal.WriteInt16(format, 2, 2);
                Marshal.WriteInt32(format, 4, Rate);
                Marshal.WriteInt32(format, 8, Rate * 4);
                Marshal.WriteInt16(format, 12, 4);
                Marshal.WriteInt16(format, 14, 16);
                Marshal.WriteInt16(format, 16, 0);
                if (client.Initialize(0, 0x00020000 | 0x00040000 | 0x80000000 | 0x08000000, 200000, 0, format, IntPtr.Zero) < 0)
                    Check(client.Initialize(0, 0x00020000 | 0x00040000, 200000, 0, format, IntPtr.Zero));
                Check(client.SetEventHandle(arrived.SafeWaitHandle.DangerousGetHandle()));
                object service;
                Guid captureId = typeof(IAudioCaptureClient).GUID;
                Check(client.GetService(ref captureId, out service));
                IAudioCaptureClient capture = (IAudioCaptureClient)service;
                Check(client.Start());
                Pump(capture, arrived);
                client.Stop();
            }
            finally
            {
                if (client != null) Marshal.ReleaseComObject(client);
                if (options != IntPtr.Zero) Marshal.FreeHGlobal(options);
                if (blob != IntPtr.Zero) Marshal.FreeHGlobal(blob);
                if (format != IntPtr.Zero) Marshal.FreeHGlobal(format);
                arrived.Close();
            }
        }

        void Pump(IAudioCaptureClient capture, AutoResetEvent arrived)
        {
            byte[] packet = new byte[Packet];
            int filled = 0;
            bool silent = true;
            while (!stop)
            {
                arrived.WaitOne(50);
                uint waiting;
                while (!stop && capture.GetNextPacketSize(out waiting) >= 0 && waiting > 0)
                {
                    IntPtr data;
                    uint frames, flags;
                    Check(capture.GetBuffer(out data, out frames, out flags, IntPtr.Zero, IntPtr.Zero));
                    int bytes = (int)frames * 4, at = 0;
                    bool quiet = (flags & 2) != 0;
                    while (at < bytes)
                    {
                        int n = Math.Min(bytes - at, Packet - filled);
                        if (quiet) Array.Clear(packet, filled, n);
                        else { Marshal.Copy(IntPtr.Add(data, at), packet, filled, n); silent = false; }
                        filled += n;
                        at += n;
                        if (filled < Packet) continue;
                        if (!silent) send(Convert.ToBase64String(packet));
                        filled = 0;
                        silent = true;
                    }
                    Check(capture.ReleaseBuffer(frames));
                }
            }
        }
    }
}
