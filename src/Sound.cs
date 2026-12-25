using System;
using System.Collections.Generic;
using System.Diagnostics;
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

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class Speakers { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpeakers { [PreserveSig] int All(int flow, uint states, out ISpeakerList list); }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpeakerList
    {
        [PreserveSig] int Count(out uint count);
        [PreserveSig] int Item(uint which, out ISpeaker speaker);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpeaker { [PreserveSig] int Activate(ref Guid id, uint context, IntPtr options, [MarshalAs(UnmanagedType.IUnknown)] out object made); }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMixer
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr id, uint flags, out IntPtr session);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr id, uint flags, out IntPtr volume);
        [PreserveSig] int Voices(out IVoiceList list);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVoiceList
    {
        [PreserveSig] int Count(out int count);
        [PreserveSig] int Item(int which, [MarshalAs(UnmanagedType.IUnknown)] out object voice);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVoice
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName(IntPtr name, IntPtr context);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, IntPtr context);
        [PreserveSig] int GetGroupingParam(out Guid group);
        [PreserveSig] int SetGroupingParam(ref Guid group, IntPtr context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr events);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr events);
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out uint process);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter { [PreserveSig] int GetPeakValue(out float peak); }

    static class Mixer
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Entry
        {
            public uint Size, Usage, Process;
            public IntPtr Heap;
            public uint Module, Threads, Parent;
            public int Priority;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File;
        }

        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint process);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool First(IntPtr list, ref Entry e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Next(IntPtr list, ref Entry e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        static HashSet<uint> Family(uint root)
        {
            HashSet<uint> all = new HashSet<uint>();
            all.Add(root);
            IntPtr list = CreateToolhelp32Snapshot(2, 0);
            if (list == new IntPtr(-1)) return all;
            List<uint[]> pairs = new List<uint[]>();
            Entry e = new Entry();
            e.Size = (uint)Marshal.SizeOf(typeof(Entry));
            for (bool more = First(list, ref e); more; more = Next(list, ref e)) pairs.Add(new uint[] { e.Process, e.Parent });
            CloseHandle(list);
            for (int found = 0; found != all.Count;)
            {
                found = all.Count;
                foreach (uint[] p in pairs) if (all.Contains(p[1]) && p[0] != 0) all.Add(p[0]);
            }
            return all;
        }

        static void Free(object o) { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); }

        public static float Peak(uint process, bool allBut)
        {
            float most = -1;
            ISpeakers speakers = null;
            ISpeakerList list = null;
            try
            {
                HashSet<uint> family = Family(process);
                speakers = (ISpeakers)new Speakers();
                uint count;
                if (speakers.All(0, 1, out list) < 0 || list.Count(out count) < 0) return -1;
                for (uint i = 0; i < count; i++)
                {
                    ISpeaker speaker = null;
                    object made = null;
                    IVoiceList voices = null;
                    try
                    {
                        Guid id = typeof(IMixer).GUID;
                        int n;
                        if (list.Item(i, out speaker) < 0 || speaker.Activate(ref id, 23, IntPtr.Zero, out made) < 0 || ((IMixer)made).Voices(out voices) < 0 || voices.Count(out n) < 0) continue;
                        for (int k = 0; k < n; k++)
                        {
                            object voice = null;
                            try
                            {
                                uint owner;
                                float peak;
                                if (voices.Item(k, out voice) < 0 || ((IVoice)voice).GetProcessId(out owner) < 0 || family.Contains(owner) == allBut) continue;
                                if (((IMeter)voice).GetPeakValue(out peak) >= 0) most = Math.Max(most, peak);
                            }
                            finally { Free(voice); }
                        }
                    }
                    finally
                    {
                        Free(voices);
                        Free(made);
                        Free(speaker);
                    }
                }
            }
            catch (COMException) { return -1; }
            catch (InvalidCastException) { return -1; }
            finally
            {
                Free(list);
                Free(speakers);
            }
            return most;
        }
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
        public volatile bool Stuck;
        string told;
        int deaf;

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
            for (int tries = 0; !stop; tries++)
            {
                long began = Stopwatch.GetTimestamp();
                string why;
                try { why = Capture(); }
                catch (DllNotFoundException) { why = "missing"; }
                catch (EntryPointNotFoundException) { why = "missing"; }
                catch (COMException ex) { why = "0x" + ex.ErrorCode.ToString("X8"); }
                catch (InvalidCastException) { why = "cast"; }
                if (stop) return;
                if ((Stopwatch.GetTimestamp() - began) / Stopwatch.Frequency > 30) tries = 0;
                Tell("stopped, " + why + ". Starting it again");
                if (tries >= 3 && !Stuck) Problem = why;
                if (why == "missing") return;
                for (int waited = 0, all = tries < 5 ? 200 : 2000; waited < all && !stop; waited += 50) Thread.Sleep(50);
            }
        }

        void Tell(string what)
        {
            if (what == told) return;
            told = what;
            Log.Say("sound: " + what);
        }

        static void Check(int hr) { if (hr < 0) throw new COMException("audio", hr); }

        string Capture()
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
                if (!done.Ready.WaitOne(3000)) return "no answer from Windows";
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
                if (!Stuck) Problem = null;
                string why = Pump(capture, arrived);
                client.Stop();
                return why;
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

        string Pump(IAudioCaptureClient capture, AutoResetEvent arrived)
        {
            byte[] packet = new byte[Packet];
            int filled = 0, audible = 0, loudest = 0;
            bool silent = true;
            long tick = Stopwatch.Frequency / 1000, now = Stopwatch.GetTimestamp() / tick, heard = now, looked = now, second = now;
            while (!stop)
            {
                arrived.WaitOne(50);
                uint waiting;
                int hr;
                while ((hr = capture.GetNextPacketSize(out waiting)) >= 0 && waiting > 0 && !stop)
                {
                    IntPtr data;
                    uint frames, flags;
                    if ((hr = capture.GetBuffer(out data, out frames, out flags, IntPtr.Zero, IntPtr.Zero)) < 0) break;
                    int bytes = (int)frames * 4, at = 0;
                    bool quiet = (flags & 2) != 0 || data == IntPtr.Zero;
                    while (at < bytes)
                    {
                        int n = Math.Min(bytes - at, Packet - filled);
                        if (quiet) Array.Clear(packet, filled, n);
                        else { Marshal.Copy(IntPtr.Add(data, at), packet, filled, n); silent = false; }
                        filled += n;
                        at += n;
                        if (filled < Packet) continue;
                        int most = silent ? 0 : Loudest(packet);
                        loudest = Math.Max(loudest, most);
                        send(silent ? "" : Convert.ToBase64String(packet));
                        filled = 0;
                        silent = true;
                    }
                    if ((hr = capture.ReleaseBuffer(frames)) < 0) break;
                }
                if (hr < 0) return "Windows ended it 0x" + hr.ToString("X8");
                now = Stopwatch.GetTimestamp() / tick;
                if (loudest > 8)
                {
                    heard = now;
                    audible = deaf = 0;
                    if (Stuck) { Stuck = false; Problem = null; }
                    if (now - second > 1000)
                    {
                        Tell("playing");
                        second = now;
                    }
                    loudest = 0;
                    continue;
                }
                if (now - heard < 1500 || now - looked < 500) continue;
                looked = now;
                float peak = Mixer.Peak(process, allBut);
                audible = peak > .002f ? audible + 1 : 0;
                if (audible == 0 && now - heard > 4000) Tell(peak < 0 ? "this program has no sound open" : "this program is quiet right now");
                if (audible < 3 || now - heard < Math.Min(30000, 1500 << deaf)) continue;
                if (++deaf >= 4)
                {
                    Stuck = true;
                    Problem = "silent";
                }
                return "this program plays (" + peak.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " in the mixer) and Windows hands over silence";
            }
            return null;
        }

        static int Loudest(byte[] packet)
        {
            int most = 0;
            for (int i = 0; i < packet.Length; i += 2) most = Math.Max(most, Math.Abs((int)(short)(packet[i] | packet[i + 1] << 8)));
            return most;
        }
    }
}
