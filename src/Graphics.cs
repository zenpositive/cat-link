using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace CatLink
{
    sealed class Graphics3D : IDisposable
    {
        public const int Bgra = 87;
        public const int Across = 16, Down = 9;
        const int Grey = 61;

        const string Recipe = @"
Texture2D<float4> grabbed : register(t0);
SamplerState between : register(s0);
cbuffer Shape : register(b0) { float2 size; float4 reach; };

float4 Cover(uint n : SV_VertexID) : SV_Position
{
    return float4(n == 1 ? 3 : -1, n == 2 ? -3 : 1, 0, 1);
}

float3 Color(float2 at, float2 r)
{
    at /= size;
    return (grabbed.SampleLevel(between, at + r, 0).rgb
        + grabbed.SampleLevel(between, at - r, 0).rgb
        + grabbed.SampleLevel(between, at + float2(r.x, -r.y), 0).rgb
        + grabbed.SampleLevel(between, at + float2(-r.x, r.y), 0).rgb) / 4;
}

float Planes(float4 at : SV_Position) : SV_Target
{
    if (at.y < size.y) return dot(Color(at.xy, reach.xy), float3(0.18259, 0.61423, 0.06201)) + 16 / 255.0;
    float3 c = Color(floor(float2(at.x / 2, at.y - size.y)) * 2 + 1, reach.zw);
    float3 share = frac(at.x / 2) < 0.5 ? float3(-0.10064, -0.33857, 0.43922) : float3(0.43922, -0.39894, -0.04027);
    return dot(c, share) + 128 / 255.0;
}";

        [StructLayout(LayoutKind.Sequential)] struct TextureShape { public uint Width, Height, Mips, Layers; public int Format; public uint Samples, Quality; public int Usage; public uint Bind, Cpu, Misc; }
        [StructLayout(LayoutKind.Sequential)] struct Mapped { public IntPtr Data; public uint Row, Depth; }
        [StructLayout(LayoutKind.Sequential)] struct BufferShape { public uint Bytes; public int Usage; public uint Bind, Cpu, Misc, Stride; }
        [StructLayout(LayoutKind.Sequential)] struct SamplerShape { public int Filter, U, V, W; public float Bias; public uint Steps; public int Compare; public float R, G, B, A, Least, Most; }
        [StructLayout(LayoutKind.Sequential)] struct Viewport { public float X, Y, Width, Height, Near, Far; }
        [StructLayout(LayoutKind.Sequential)] struct Box { public uint Left, Top, Front, Right, Bottom, Back; }

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, out int level, out IntPtr context);
        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
        static extern int D3DCompile(byte[] text, IntPtr length, IntPtr name, IntPtr defines, IntPtr include, string entry, string kind, uint flags, uint more, out IntPtr code, out IntPtr errors);
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void Move(IntPtr to, IntPtr from, UIntPtr bytes);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MakeTexture(IntPtr self, ref TextureShape shape, IntPtr data, out IntPtr texture);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MakeBuffer(IntPtr self, ref BufferShape shape, ref Mapped data, out IntPtr buffer);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MakeSampler(IntPtr self, ref SamplerShape shape, out IntPtr sampler);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MakeShader(IntPtr self, IntPtr code, IntPtr length, IntPtr linkage, out IntPtr shader);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MakeView(IntPtr self, IntPtr texture, IntPtr shape, out IntPtr view);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr Read(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Copy(IntPtr self, IntPtr to, IntPtr from);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void CopyPart(IntPtr self, IntPtr to, uint toPart, uint x, uint y, uint z, IntPtr from, uint fromPart, ref Box box);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int MapIt(IntPtr self, IntPtr what, uint part, int how, uint flags, out Mapped mapped);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void UnmapIt(IntPtr self, IntPtr what, uint part);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Describe(IntPtr self, out TextureShape shape);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Bind(IntPtr self, uint first, uint count, ref IntPtr what);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void BindShader(IntPtr self, IntPtr shader, IntPtr parts, uint count);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void BindOne(IntPtr self, IntPtr what);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void BindNumber(IntPtr self, int value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void BindTarget(IntPtr self, uint count, ref IntPtr target, IntPtr depth);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void BindBlend(IntPtr self, IntPtr state, IntPtr factor, uint mask);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void BindDepth(IntPtr self, IntPtr state, uint reference);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void BindViewport(IntPtr self, uint count, ref Viewport viewport);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void DrawIt(IntPtr self, uint count, uint first);

        static readonly Guid queueId = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
        static readonly Guid lockId = new Guid("9b7e4e00-342c-4106-a19f-4f2704f689f0");

        public IntPtr Device;
        IntPtr context, cover, planes, sampler, shape, last, lastView, flat, flatView, readable, probe;
        Copy copy;
        CopyPart copyPart;
        MapIt map;
        UnmapIt unmap;
        BindShader useCover, usePlanes;
        Bind usePicture, useSampler, useShape;
        BindOne useLayout, useRaster;
        BindNumber useCorners;
        BindTarget useTarget;
        BindBlend useBlend;
        BindDepth useDepth;
        BindViewport useViewport;
        DrawIt draw;
        public int SourceWidth, SourceHeight, Width, Height;
        public bool OnCard;
        public string WhyNot;

        public Graphics3D(IntPtr card)
        {
            int level, hr = -1;
            if (card != IntPtr.Zero) hr = D3D11CreateDevice(card, 0, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out Device, out level, out context);
            if (hr < 0) hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out Device, out level, out context);
            if (hr < 0) hr = D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out Device, out level, out context);
            Com.Need(hr, "graphics");
            IntPtr guard = Com.TryAs(context, lockId);
            if (guard != IntPtr.Zero) Com.Method<Com.Whole>(guard, 5)(guard, 1);
            Com.Free(ref guard);
            copy = Com.Method<Copy>(context, 47);
            copyPart = Com.Method<CopyPart>(context, 46);
            map = Com.Method<MapIt>(context, 14);
            unmap = Com.Method<UnmapIt>(context, 15);
            IntPtr queue = Com.TryAs(Device, queueId);
            if (queue != IntPtr.Zero) Com.Method<Com.Whole>(queue, 10)(queue, 7);
            Com.Free(ref queue);
        }

        IntPtr Texture(int width, int height, int format, uint bind)
        {
            TextureShape s = new TextureShape();
            s.Width = (uint)width;
            s.Height = (uint)height;
            s.Mips = s.Layers = s.Samples = 1;
            s.Format = format;
            if (bind == 0) { s.Usage = 3; s.Cpu = 0x20000; }
            s.Bind = bind;
            IntPtr t;
            Com.Need(Com.Method<MakeTexture>(Device, 5)(Device, ref s, IntPtr.Zero, out t), "texture " + format);
            return t;
        }

        public static void Fit(int width, int height, int lines, Native.Point screen, out int w, out int h)
        {
            double wide = Math.Round(lines * 16 / 9.0), high = lines;
            if (screen.X > 0) { wide = Math.Min(wide, screen.X); high = Math.Min(high, screen.Y); }
            double k = Math.Min(1, Math.Min(wide / width, high / height));
            w = Math.Max(16, (int)Math.Round(width * k) & ~1);
            h = Math.Max(16, (int)Math.Round(height * k) & ~1);
        }

        public void Shape(int width, int height, int lines, Native.Point screen)
        {
            DropShape();
            SourceWidth = width;
            SourceHeight = height;
            Fit(width, height, lines, screen, out Width, out Height);
            last = Texture(width, height, Bgra, 8);
            OnCard = false;
            if (WhyNot == null)
                try { UseCard(); OnCard = true; return; }
                catch (Refused r) { WhyNot = r.Message; }
                catch (DllNotFoundException) { WhyNot = "no shader compiler"; }
                catch (EntryPointNotFoundException) { WhyNot = "no shader compiler"; }
            UseProcessor(WhyNot);
        }

        public void UseProcessor(string why)
        {
            WhyNot = why;
            OnCard = false;
            DropCard();
            Com.Free(ref readable);
            readable = Texture(SourceWidth, SourceHeight, Bgra, 0);
        }

        IntPtr Shader(string entry, string kind, int slot)
        {
            byte[] text = Encoding.ASCII.GetBytes(Recipe);
            IntPtr code, errors, made;
            int hr = D3DCompile(text, new IntPtr(text.Length), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, entry, kind, 0, 0, out code, out errors);
            Com.Free(ref errors);
            Com.Need(hr, "shader " + entry);
            try { Com.Need(Com.Method<MakeShader>(Device, slot)(Device, Com.Method<Read>(code, 3)(code), Com.Method<Read>(code, 4)(code), IntPtr.Zero, out made), "shader " + entry); }
            finally { Com.Free(ref code); }
            return made;
        }

        IntPtr View(IntPtr texture, int slot, string step)
        {
            IntPtr view;
            Com.Need(Com.Method<MakeView>(Device, slot)(Device, texture, IntPtr.Zero, out view), step);
            return view;
        }

        void Tools()
        {
            if (sampler != IntPtr.Zero) return;
            useShape = Com.Method<Bind>(context, 16);
            usePicture = Com.Method<Bind>(context, 8);
            useSampler = Com.Method<Bind>(context, 10);
            usePlanes = Com.Method<BindShader>(context, 9);
            useCover = Com.Method<BindShader>(context, 11);
            useLayout = Com.Method<BindOne>(context, 17);
            useCorners = Com.Method<BindNumber>(context, 24);
            useTarget = Com.Method<BindTarget>(context, 33);
            useBlend = Com.Method<BindBlend>(context, 35);
            useDepth = Com.Method<BindDepth>(context, 36);
            useRaster = Com.Method<BindOne>(context, 43);
            useViewport = Com.Method<BindViewport>(context, 44);
            draw = Com.Method<DrawIt>(context, 13);
            Com.Free(ref cover);
            Com.Free(ref planes);
            cover = Shader("Cover", "vs_4_0", 12);
            planes = Shader("Planes", "ps_4_0", 15);
            SamplerShape s = new SamplerShape();
            s.Filter = 0x14;
            s.U = s.V = s.W = 3;
            s.Steps = 1;
            s.Compare = 1;
            s.Most = float.MaxValue;
            Com.Need(Com.Method<MakeSampler>(Device, 23)(Device, ref s, out sampler), "sampler");
        }

        void UseCard()
        {
            Tools();
            float x = SourceWidth / (float)Width, y = SourceHeight / (float)Height;
            float[] numbers = { Width, Height, 0, 0, (x - 1) / 4 / SourceWidth, (y - 1) / 4 / SourceHeight, (2 * x - 1) / 4 / SourceWidth, (2 * y - 1) / 4 / SourceHeight };
            GCHandle held = GCHandle.Alloc(numbers, GCHandleType.Pinned);
            try
            {
                BufferShape b = new BufferShape();
                b.Bytes = 32;
                b.Bind = 4;
                Mapped first = new Mapped();
                first.Data = held.AddrOfPinnedObject();
                Com.Need(Com.Method<MakeBuffer>(Device, 3)(Device, ref b, ref first, out shape), "shape");
            }
            finally { held.Free(); }
            lastView = View(last, 7, "picture view");
            flat = Texture(Width, Height * 3 / 2, Grey, 0x20);
            flatView = View(flat, 9, "planes view");
            readable = Texture(Width, Height * 3 / 2, Grey, 0);
        }

        void Paint()
        {
            Viewport v = new Viewport();
            v.Width = Width;
            v.Height = Height * 3 / 2;
            v.Far = 1;
            useLayout(context, IntPtr.Zero);
            useCorners(context, 4);
            useCover(context, cover, IntPtr.Zero, 0);
            usePlanes(context, planes, IntPtr.Zero, 0);
            useShape(context, 0, 1, ref shape);
            usePicture(context, 0, 1, ref lastView);
            useSampler(context, 0, 1, ref sampler);
            useRaster(context, IntPtr.Zero);
            useViewport(context, 1, ref v);
            useBlend(context, IntPtr.Zero, IntPtr.Zero, 0xFFFFFFFF);
            useDepth(context, IntPtr.Zero, 0);
            useTarget(context, 1, ref flatView, IntPtr.Zero);
            draw(context, 3, 0);
        }

        static int Light(int c) { return (47 * (c >> 16 & 255) + 157 * (c >> 8 & 255) + 16 * (c & 255) + 4224) >> 8; }

        Mapped Probe(IntPtr from, int width, int height)
        {
            if (probe == IntPtr.Zero) probe = Texture(Across, Down, Bgra, 0);
            for (int i = 0; i < Across * Down; i++)
            {
                Box b = new Box();
                b.Left = (uint)((2 * (i % Across) + 1) * width / (2 * Across));
                b.Top = (uint)((2 * (i / Across) + 1) * height / (2 * Down));
                b.Right = b.Left + 1;
                b.Bottom = b.Top + 1;
                b.Back = 1;
                copyPart(context, probe, 0, (uint)(i % Across), (uint)(i / Across), 0, from, 0, ref b);
            }
            Mapped m;
            Com.Need(map(context, probe, 0, 1, 0, out m), "probe");
            return m;
        }

        public int Glance(IntPtr texture, int width, int height)
        {
            Mapped m = Probe(texture, width, height);
            int most = 0;
            for (int i = 0; i < Across * Down; i++) most = Math.Max(most, Light(Marshal.ReadInt32(m.Data, i / Across * (int)m.Row + i % Across * 4)));
            unmap(context, probe, 0);
            return most;
        }

        public void Compare(IntPtr sent, Facts facts)
        {
            int points = Across * Down, before = 0, after = 0, clear = 0;
            char[] grabbed = new char[points], given = new char[points];
            Mapped m = Probe(last, SourceWidth, SourceHeight);
            try
            {
                for (int i = 0; i < points; i++)
                {
                    int c = Marshal.ReadInt32(m.Data, i / Across * (int)m.Row + i % Across * 4), light = Light(c);
                    int x = (2 * (i % Across) + 1) * SourceWidth / (2 * Across) * Width / SourceWidth, y = (2 * (i / Across) + 1) * SourceHeight / (2 * Down) * Height / SourceHeight;
                    int now = Marshal.ReadByte(sent, y * Width + x);
                    facts.Most = Math.Max(facts.Most, light);
                    before += light;
                    after += now;
                    if ((c >> 24 & 255) < 128) clear++;
                    grabbed[i] = Shade(light);
                    given[i] = Shade(now);
                }
            }
            finally { unmap(context, probe, 0); }
            facts.Average = before / points;
            facts.After = after / points;
            facts.Clear = clear * 100 / points;
            facts.Grabbed = new string(grabbed);
            facts.Sent = new string(given);
        }

        static char Shade(int light) { return "0123456789abcdef"[Math.Max(0, Math.Min(15, (light - 16) * 16 / 220))]; }

        public void Take(IntPtr texture) { copy(context, last, texture); }

        public static int Size(IntPtr texture, out int width, out int height)
        {
            TextureShape s;
            Com.Method<Describe>(texture, 10)(texture, out s);
            width = (int)s.Width;
            height = (int)s.Height;
            return s.Format;
        }

        public int Light(IntPtr texture)
        {
            int w, h, most = 0;
            if (texture == IntPtr.Zero) texture = last;
            if (texture == IntPtr.Zero || Size(texture, out w, out h) != Bgra) return 0;
            IntPtr look = Texture(w, h, Bgra, 0);
            try
            {
                copy(context, look, texture);
                Mapped m;
                Com.Need(map(context, look, 0, 1, 0, out m), "look back");
                try
                {
                    for (int y = 0; y < 36; y++)
                        for (int x = 0; x < 64; x++)
                        {
                            int c = Marshal.ReadInt32(m.Data, (2 * y + 1) * h / 72 * (int)m.Row + (2 * x + 1) * w / 128 * 4);
                            most = Math.Max(most, Light(c));
                        }
                }
                finally { unmap(context, look, 0); }
            }
            finally { Com.Free(ref look); }
            return most;
        }

        public void Prepare()
        {
            if (OnCard) Paint();
            copy(context, readable, OnCard ? flat : last);
        }

        public int Write(IntPtr to)
        {
            Mapped m;
            Com.Need(map(context, readable, 0, 1, 0, out m), "read back");
            try { return OnCard ? CopyPlanes(m, to) : Convert(m, to); }
            finally { unmap(context, readable, 0); }
        }

        int CopyPlanes(Mapped m, IntPtr to)
        {
            int rows = Height * 3 / 2, light = 0;
            if (m.Row == Width) Move(to, m.Data, new UIntPtr((uint)(Width * rows)));
            else for (int y = 0; y < rows; y++) Move(IntPtr.Add(to, y * Width), IntPtr.Add(m.Data, y * (int)m.Row), new UIntPtr((uint)Width));
            for (int y = Height / 32; y < Height; y += Height / 16)
                for (int x = Width / 32; x < Width; x += Width / 16) light = Math.Max(light, Marshal.ReadByte(to, y * Width + x));
            return light;
        }

        unsafe int Convert(Mapped m, IntPtr to)
        {
            int w = Width, h = Height, row = (int)m.Row, sw = SourceWidth, sh = SourceHeight;
            byte* from = (byte*)m.Data, luma = (byte*)to, chroma = luma + w * h;
            int[] column = new int[w];
            for (int x = 0; x < w; x++) column[x] = Math.Min(sw - 1, (int)((x + 0.5) * sw / w)) * 4;
            int[] lights = new int[h];
            Parallel.For(0, h, delegate (int y)
            {
                byte* line = from + (long)Math.Min(sh - 1, (int)((y + 0.5) * sh / h)) * row;
                byte* l = luma + y * w;
                int most = 0;
                for (int x = 0; x < w; x++)
                {
                    byte* p = line + column[x];
                    int v = (47 * p[2] + 157 * p[1] + 16 * p[0] + 4224) >> 8;
                    l[x] = (byte)v;
                    if (v > most) most = v;
                }
                lights[y] = most;
                if ((y & 1) != 0) return;
                byte* c = chroma + (y / 2) * w;
                for (int x = 0; x < w; x += 2)
                {
                    byte* p = line + column[x];
                    c[x] = (byte)((-26 * p[2] - 87 * p[1] + 112 * p[0] + 32896) >> 8);
                    c[x + 1] = (byte)((112 * p[2] - 102 * p[1] - 10 * p[0] + 32896) >> 8);
                }
            });
            int light = 0;
            foreach (int v in lights) if (v > light) light = v;
            return light;
        }

        void DropCard()
        {
            Com.Free(ref lastView);
            Com.Free(ref flatView);
            Com.Free(ref flat);
            Com.Free(ref shape);
        }

        void DropShape()
        {
            DropCard();
            Com.Free(ref readable);
            Com.Free(ref probe);
            Com.Free(ref last);
        }

        public void Dispose()
        {
            DropShape();
            Com.Free(ref sampler);
            Com.Free(ref planes);
            Com.Free(ref cover);
            Com.Free(ref context);
            Com.Free(ref Device);
        }
    }
}
