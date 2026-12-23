using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CatLink
{
    static class Codec
    {
        public static byte[] Utf8(string s) { return new UTF8Encoding(false).GetBytes(s); }

        public static string To64(byte[] b) { return To64(b, b.Length); }

        public static string To64(byte[] b, int n)
        {
            return Convert.ToBase64String(b, 0, n).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static byte[] From64(string s)
        {
            string t = s.Replace('-', '+').Replace('_', '/');
            return Convert.FromBase64String(t.PadRight(t.Length + (4 - t.Length % 4) % 4, '='));
        }

        public static string Text64(string s) { return To64(Utf8(s)); }

        public static string Words(string encoded, int most)
        {
            try { return Clean(Encoding.UTF8.GetString(From64(encoded)), most); }
            catch (FormatException) { return ""; }
        }

        public static string Clean(string raw, int most)
        {
            StringBuilder s = new StringBuilder();
            foreach (char c in raw)
            {
                UnicodeCategory k = CharUnicodeInfo.GetUnicodeCategory(c);
                if (k == UnicodeCategory.Control || k == UnicodeCategory.Format || k == UnicodeCategory.PrivateUse || k == UnicodeCategory.LineSeparator || k == UnicodeCategory.ParagraphSeparator) continue;
                s.Append(c);
                if (s.Length == most) break;
            }
            return s.ToString().Trim();
        }

        public static byte[] Sign(byte[] key, string message)
        {
            using (HMACSHA256 h = new HMACSHA256(key)) return h.ComputeHash(Utf8(message));
        }

        public static bool Same(byte[] a, byte[] b, int n)
        {
            if (a == null || b == null || a.Length < n || b.Length != n) return false;
            int d = 0;
            for (int i = 0; i < n; i++) d |= a[i] ^ b[i];
            return d == 0;
        }

        public static byte[] Random(int n)
        {
            byte[] b = new byte[n];
            using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b);
            return b;
        }

        public static string Pick(string alphabet, int n)
        {
            StringBuilder s = new StringBuilder(n);
            int limit = 256 - 256 % alphabet.Length;
            while (s.Length < n)
                foreach (byte b in Random(n))
                    if (b < limit && s.Length < n) s.Append(alphabet[b % alphabet.Length]);
            return s.ToString();
        }
    }

    sealed class Invite
    {
        const string IdLetters = "abcdefghjkmnpqrstuvwxyz23456789";
        const string PasswordLetters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        public const int IdLength = 12, PasswordLength = 24;

        public string Id, Password, VdoPassword;
        public byte[] Key;

        public static Invite Create() { return From(Codec.Pick(IdLetters, IdLength), Codec.Pick(PasswordLetters, PasswordLength)); }

        public static Invite From(string id, string password)
        {
            Invite v = new Invite();
            v.Id = id;
            v.Password = password;
            byte[] bits;
            using (Rfc2898DeriveBytes d = new Rfc2898DeriveBytes(Codec.Utf8(password), Codec.Utf8("catlink 1\n" + id), 200000, HashAlgorithmName.SHA256))
                bits = d.GetBytes(64);
            StringBuilder s = new StringBuilder(32);
            for (int i = 0; i < 16; i++) s.Append(bits[i].ToString("x2", CultureInfo.InvariantCulture));
            v.VdoPassword = s.ToString();
            v.Key = new byte[32];
            Array.Copy(bits, 32, v.Key, 0, 32);
            return v;
        }

        static string Only(string s, string letters)
        {
            StringBuilder kept = new StringBuilder();
            foreach (char c in s) if (letters.IndexOf(c) >= 0) kept.Append(c);
            return kept.ToString();
        }

        public static string CleanId(string typed) { return Only(typed.ToLowerInvariant(), IdLetters); }

        public static string CleanPassword(string typed) { return Only(typed.ToUpperInvariant(), PasswordLetters); }

        public static bool Read(string text, out string id, out string password)
        {
            id = password = null;
            foreach (string line in (text ?? "").Split('\n'))
            {
                int colon = line.IndexOf(':');
                if (colon < 0) continue;
                string name = line.Substring(0, colon).Trim(), value = line.Substring(colon + 1);
                if (name.EndsWith("Stream ID", StringComparison.OrdinalIgnoreCase)) id = CleanId(value);
                else if (name.EndsWith("Password", StringComparison.OrdinalIgnoreCase)) password = CleanPassword(value);
            }
            return id != null && password != null && id.Length == IdLength && password.Length == PasswordLength;
        }

        public string Spaced { get { return Space(Password); } }

        public static string Space(string password)
        {
            StringBuilder s = new StringBuilder();
            for (int i = 0; i < password.Length; i++)
            {
                if (i > 0 && i % 4 == 0) s.Append('-');
                s.Append(password[i]);
            }
            return s.ToString();
        }
    }

    sealed class Pipe : IDisposable
    {
        readonly Aes aes;
        readonly ICryptoTransform blocks;
        readonly HMACSHA256 mac;
        long count;

        public bool Torn;

        public Pipe(byte[] root, string who)
        {
            aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.ECB;
            aes.Padding = PaddingMode.None;
            aes.Key = Codec.Sign(root, who + " encrypts");
            blocks = aes.CreateEncryptor();
            mac = new HMACSHA256(Codec.Sign(root, who + " signs"));
        }

        byte[] Mix(long n, byte[] data)
        {
            int size = (data.Length + 15) / 16 * 16;
            byte[] pad = new byte[size], key = new byte[size], result = new byte[data.Length];
            for (int at = 0, i = 0; at < size; at += 16, i++)
            {
                for (int k = 0; k < 8; k++) pad[at + k] = (byte)(n >> (56 - 8 * k));
                for (int k = 0; k < 4; k++) pad[at + 12 + k] = (byte)(i >> (24 - 8 * k));
            }
            if (size > 0) blocks.TransformBlock(pad, 0, size, key, 0);
            for (int i = 0; i < result.Length; i++) result[i] = (byte)(data[i] ^ key[i]);
            return result;
        }

        byte[] Tag(string number, string body) { return mac.ComputeHash(Codec.Utf8(number + "\n" + body)); }

        public string Seal(string text)
        {
            string number = (++count).ToString(CultureInfo.InvariantCulture), body = Codec.To64(Mix(count, Codec.Utf8(text)));
            return number + " " + body + " " + Codec.To64(Tag(number, body), 16);
        }

        public string Open(string sealedText, int most, bool everyOne)
        {
            if (sealedText.Length > most) return null;
            string[] p = sealedText.Split(' ');
            long n;
            if (p.Length != 3 || !long.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out n) || n <= count) return null;
            try
            {
                if (!Codec.Same(Tag(p[0], p[1]), Codec.From64(p[2]), 16)) return null;
                if (everyOne && n != count + 1)
                {
                    Torn = true;
                    return null;
                }
                byte[] body = Codec.From64(p[1]);
                count = n;
                return Encoding.UTF8.GetString(Mix(n, body));
            }
            catch (FormatException) { return null; }
        }

        public void Dispose()
        {
            blocks.Dispose();
            aes.Dispose();
            mac.Dispose();
        }
    }

    sealed class Greeting
    {
        public string Nonce, Line;

        public Greeting(Invite v, string name, byte[] resumeKey)
        {
            Nonce = Codec.To64(Codec.Random(32));
            string who = Codec.Text64(name), proof = resumeKey == null ? "-" : Codec.To64(Codec.Sign(resumeKey, "resume\n" + Nonce));
            Line = "h2 " + Nonce + " " + who + " " + proof + " " + Program.Version + " " + Codec.To64(Codec.Sign(v.Key, Link.Hello(v, Nonce, who, proof, Program.Version)));
        }
    }

    sealed class Link : IDisposable
    {
        const int SlowMost = 60000, FastMost = 6000;

        public string Name = "", Version = "", Reply;
        public bool Proven, Resumed;
        public readonly byte[] ResumeKey;
        readonly string friendNonce, quit;
        readonly byte[] friendQuit;
        readonly Pipe slowIn, slowOut, fastIn, fastOut;

        Link(Invite v, string friendNonce, string hostNonce, bool host)
        {
            this.friendNonce = friendNonce;
            byte[] root = Codec.Sign(v.Key, "session 2\n" + v.Id + "\n" + friendNonce + "\n" + hostNonce);
            string me = host ? "host" : "friend", them = host ? "friend" : "host";
            slowOut = new Pipe(root, me);
            slowIn = new Pipe(root, them);
            fastOut = new Pipe(root, me + " fast");
            fastIn = new Pipe(root, them + " fast");
            ResumeKey = Codec.Sign(root, "resume");
            friendQuit = Codec.Sign(root, "friend quits");
            quit = "q " + Codec.To64(friendQuit);
        }

        internal static string Hello(Invite v, string nonce, string who, string proof, string version)
        {
            return "friend 2\n" + v.Id + "\n" + nonce + "\n" + who + "\n" + proof + "\n" + version;
        }

        static string Answer(Invite v, string friendNonce, string hostNonce) { return "host 2\n" + v.Id + "\n" + friendNonce + "\n" + hostNonce; }

        public static bool Vouched(Invite v, string payload)
        {
            if (payload.Length > 700) return false;
            string[] p = payload.Split(' ');
            if (p.Length != 6 || p[0] != "h2" || p[1].Length != 43 || p[2].Length > 200 || p[4].Length > 20) return false;
            try { return Codec.Same(Codec.Sign(v.Key, Hello(v, p[1], p[2], p[3], p[4])), Codec.From64(p[5]), 32); }
            catch (FormatException) { return false; }
        }

        public static bool OldPage(Invite v, string payload)
        {
            string[] p = payload.Split(' ');
            if (payload.Length > 600 || p.Length != 5 || p[0] != "h") return false;
            try { return Codec.Same(Codec.Sign(v.Key, "friend\n" + v.Id + "\n" + p[1] + "\n" + p[2] + "\n" + p[3]), Codec.From64(p[4]), 32); }
            catch (FormatException) { return false; }
        }

        public static Link Greet(Invite v, string payload, Link current, byte[] resumeKey)
        {
            if (!Vouched(v, payload)) return null;
            string[] p = payload.Split(' ');
            if (current != null && current.friendNonce == p[1]) return current;
            string mine = Codec.To64(Codec.Random(32));
            Link l = new Link(v, p[1], mine, true);
            l.Name = Codec.Words(p[2], 24);
            if (l.Name.Length == 0) l.Name = "Someone";
            l.Version = Codec.Clean(p[4], 20);
            l.Reply = "h2 " + mine + " " + Codec.To64(Codec.Sign(v.Key, Answer(v, p[1], mine)));
            if (resumeKey != null && p[3] != "-")
                try { l.Resumed = Codec.Same(Codec.Sign(resumeKey, "resume\n" + p[1]), Codec.From64(p[3]), 32); }
                catch (FormatException) { }
            return l;
        }

        public static Link Meet(Invite v, Greeting mine, string payload)
        {
            string[] p = payload.Split(' ');
            if (payload.Length > 200 || p.Length != 3 || p[0] != "h2" || p[1].Length != 43) return null;
            try { if (!Codec.Same(Codec.Sign(v.Key, Answer(v, mine.Nonce, p[1])), Codec.From64(p[2]), 32)) return null; }
            catch (FormatException) { return null; }
            return new Link(v, mine.Nonce, p[1], false);
        }

        public string Seal(string text) { return "b " + slowOut.Seal(text); }

        public string Open(string payload) { return payload.StartsWith("b ", StringComparison.Ordinal) ? slowIn.Open(payload.Substring(2), SlowMost, true) : null; }

        public bool Torn { get { return slowIn.Torn; } }

        public string SealFast(string text) { return fastOut.Seal(text); }

        public string OpenFast(string payload) { return fastIn.Open(payload, FastMost, false); }

        public string Quit { get { return quit; } }

        public bool Quits(string payload)
        {
            if (!Proven || payload.Length != 45 || !payload.StartsWith("q ", StringComparison.Ordinal)) return false;
            try { return Codec.Same(friendQuit, Codec.From64(payload.Substring(2)), 32); }
            catch (FormatException) { return false; }
        }

        public void Dispose()
        {
            slowIn.Dispose();
            slowOut.Dispose();
            fastIn.Dispose();
            fastOut.Dispose();
        }
    }
}
