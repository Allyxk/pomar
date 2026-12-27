using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO.Ports;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace Pomar
{
    /// <summary>
    /// Bateria dos headsets Havit H2015 Pro e parentes, pelo adaptador USB. So pergunta; nunca muda nada no fone.
    /// Protocolo documentado por Felipe Mayer em github.com/FelipeMayerDev/havit-2015pro-monitor (licenca MIT).
    /// </summary>
    public static class Fone
    {
        static readonly string[] Ids = { "VID_373B&PID_11CB", "VID_373B&PID_11CA", "VID_373B&PID_1203", "VID_373B&PID_1204", "VID_3206&PID_0861", "VID_3206&PID_0871", "VID_3206&PID_0881" };
        // Senha fixa do programa do fabricante, igual para todos os aparelhos.
        const string Pass = "beibinghe&huajuxin&jemho";

        /// <summary>Porta do adaptador ligado agora, ou nada.</summary>
        public static string Port()
        {
            List<string> live = new List<string>(SerialPort.GetPortNames());
            using (RegistryKey usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB"))
            {
                if (usb == null || live.Count == 0) return null;
                foreach (string dev in usb.GetSubKeyNames())
                {
                    if (!Array.Exists(Ids, delegate(string i) { return dev.StartsWith(i, StringComparison.OrdinalIgnoreCase); })) continue;
                    using (RegistryKey d = usb.OpenSubKey(dev))
                        foreach (string inst in d.GetSubKeyNames())
                            using (RegistryKey p = d.OpenSubKey(inst + @"\Device Parameters"))
                            {
                                string n = p == null ? null : p.GetValue("PortName") as string;
                                if (n != null && live.Contains(n)) return n;
                            }
                }
            }
            return null;
        }

        /// <summary>Nome do aparelho de som do adaptador, como "H2015 Pro".</summary>
        public static string Name()
        {
            using (RegistryKey usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB"))
                foreach (string dev in usb.GetSubKeyNames())
                {
                    if (!Array.Exists(Ids, delegate(string i) { return dev.StartsWith(i, StringComparison.OrdinalIgnoreCase); })) continue;
                    using (RegistryKey d = usb.OpenSubKey(dev))
                        foreach (string inst in d.GetSubKeyNames())
                            using (RegistryKey p = d.OpenSubKey(inst))
                            {
                                string n = p.GetValue("FriendlyName") as string;
                                if (n != null && string.Equals(p.GetValue("Class") as string ?? "MEDIA", "MEDIA", StringComparison.OrdinalIgnoreCase) && n.IndexOf("(COM") < 0) return n.Substring(n.LastIndexOf(';') + 1);
                            }
                }
            return null;
        }

        /// <summary>Bateria de 1 a 100, ou -1 com o fone desligado. Porta em uso por outro programa: UnauthorizedAccessException.</summary>
        public static int Read(string port, out bool charging)
        {
            charging = false;
            using (SerialPort s = new SerialPort(port, 115200))
            {
                s.DtrEnable = s.RtsEnable = true; s.ReadTimeout = s.WriteTimeout = 1500; s.Open(); s.DiscardInBuffer();
                Stopwatch t = Stopwatch.StartNew();
                Send(s, 1, Token()); if (Wait(s, 1, t) == null) return -1;
                Send(s, 2, new byte[2]); if (Wait(s, 2, t) == null) return -1;
                Send(s, 3, new byte[1]); byte[] r = Wait(s, 3, t);
                if (r == null || r.Length < 2 || r[0] != 0) return -1;
                int v = r[1] & 0x7F; charging = (r[1] & 0x80) != 0;
                return v < 1 || v > 100 ? -1 : v;
            }
        }

        static byte[] Token()
        {
            byte[] raw = new byte[32]; const string abc = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            using (RandomNumberGenerator g = RandomNumberGenerator.Create()) g.GetBytes(raw);
            for (int i = 0; i < raw.Length; i++) raw[i] = (byte)abc[raw[i] % abc.Length];
            using (SHA256 h = SHA256.Create())
            using (Aes a = Aes.Create())
            {
                byte[] key = h.ComputeHash(Encoding.ASCII.GetBytes(Pass)), iv = new byte[16]; Array.Copy(key, iv, 16);
                a.Mode = CipherMode.CBC; a.Padding = PaddingMode.None; a.Key = key; a.IV = iv;
                using (ICryptoTransform e = a.CreateEncryptor()) return e.TransformFinalBlock(raw, 0, raw.Length);
            }
        }

        // Quadro de 64 bytes: tamanho, grupo 0 (sistema), comando e dados.
        static void Send(SerialPort s, byte cmd, byte[] data)
        {
            byte[] f = new byte[64]; f[0] = (byte)(data.Length + 2); f[2] = cmd; Array.Copy(data, 0, f, 3, data.Length); s.Write(f, 0, 64);
        }

        static byte[] Wait(SerialPort s, byte cmd, Stopwatch t)
        {
            byte[] f = new byte[64];
            try
            {
                while (t.ElapsedMilliseconds < 4000)
                {
                    for (int n = 0; n < 64; ) n += s.Read(f, n, 64 - n);
                    if (f[1] != 0 || (f[2] & 0x7F) != cmd || f[0] < 2 || f[0] > 63) continue;   // aviso de outro assunto
                    byte[] r = new byte[f[0] - 2]; Array.Copy(f, 3, r, 0, r.Length); return r;
                }
            }
            catch (TimeoutException) { }
            return null;
        }
    }
}
