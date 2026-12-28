// Captura HDR: capturas de pantalla que se ven bien con el HDR de Windows activado.
// Lee la pantalla en scRGB (coma flotante) y la convierte a un PNG normal.
// Compilar: codigo\compilar.bat
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Captura HDR")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

static class Win {
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
    [DllImport("user32.dll")] public static extern int GetDisplayConfigBufferSizes(uint f, out uint p, out uint m);
    [DllImport("user32.dll")] public static extern int QueryDisplayConfig(uint f, ref uint np, byte[] p, ref uint nm, byte[] m, IntPtr t);
    [DllImport("user32.dll")] public static extern int DisplayConfigGetDeviceInfo(byte[] b);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int l, t, r, b; }

    // Brillo del blanco normal de Windows en esa pantalla, en nits.
    public static double BlancoSdr(string pantalla) {
        try {
            uint np, nm; if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return 80;
            byte[] p = new byte[np * 72], m = new byte[nm * 64];
            if (QueryDisplayConfig(2, ref np, p, ref nm, m, IntPtr.Zero) != 0) return 80;
            for (int i = 0; i < np; i++) {
                byte[] n = new byte[84]; Cab(n, 1, p, i * 72, i * 72 + 8);
                if (DisplayConfigGetDeviceInfo(n) != 0) continue;
                if (Encoding.Unicode.GetString(n, 20, 64).TrimEnd('\0') != pantalla) continue;
                byte[] w = new byte[24]; Cab(w, 11, p, i * 72 + 20, i * 72 + 28);
                if (DisplayConfigGetDeviceInfo(w) != 0) return 80;
                uint v = BitConverter.ToUInt32(w, 20); return v == 0 ? 80 : v * 80.0 / 1000;
            }
        } catch { }
        return 80;
    }
    static void Cab(byte[] b, int tipo, byte[] p, int luid, int id) {
        BitConverter.GetBytes(tipo).CopyTo(b, 0); BitConverter.GetBytes(b.Length).CopyTo(b, 4);
        Array.Copy(p, luid, b, 8, 8); Array.Copy(p, id, b, 16, 4);
    }
}

class Foto { public Bitmap Img; public Rectangle Zona; public string Nota; }

static unsafe class Pantalla {
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid g, out IntPtr f);
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr a, int t, IntPtr sw, uint f, IntPtr fl, uint n, uint sdk, out IntPtr dev, IntPtr lvl, out IntPtr ctx);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct OD { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name; public Win.RECT r; public int att, rot; public IntPtr mon; }
    [StructLayout(LayoutKind.Sequential)] struct Info { public long present, mouse; public uint acc; public int coal, prot, px, py, pv; public uint meta, shape; }
    [StructLayout(LayoutKind.Sequential)] struct TD { public uint w, h, mip, arr; public int fmt; public uint sc, sq; public int usage; public uint bind, cpu, misc; }
    [StructLayout(LayoutKind.Sequential)] struct MS { public IntPtr p; public uint row, dep; }
    delegate int DQi(IntPtr s, ref Guid g, out IntPtr o); delegate uint DRel(IntPtr s);
    delegate int DEnum(IntPtr s, uint i, out IntPtr o); delegate int DDesc(IntPtr s, out OD d);
    delegate int DDup(IntPtr s, IntPtr dev, uint fl, uint n, int[] f, out IntPtr o);
    delegate int DAcq(IntPtr s, uint ms, out Info i, out IntPtr r); delegate int DHr(IntPtr s);
    delegate void DTex(IntPtr s, out TD d); delegate int DMk(IntPtr s, ref TD d, IntPtr init, out IntPtr t);
    delegate void DCopy(IntPtr s, IntPtr dst, IntPtr src);
    delegate int DMap(IntPtr s, IntPtr r, uint sub, int type, uint fl, out MS m); delegate void DUn(IntPtr s, IntPtr r, uint sub);

    static T F<T>(IntPtr o, int i) { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), i * IntPtr.Size), typeof(T)); }
    static void C(int hr, string w) { if (hr < 0) throw new Exception(w + " (0x" + hr.ToString("x8") + ")"); }
    static void Suelta(ref IntPtr o) { if (o != IntPtr.Zero) { F<DRel>(o, 2)(o); o = IntPtr.Zero; } }
    static IntPtr Q(IntPtr o, string g) { Guid id = new Guid(g); IntPtr r; C(F<DQi>(o, 0)(o, ref id, out r), "Windows no ofrece la interfaz necesaria"); return r; }

    public static Foto Captura(Point donde) {
        IntPtr fab = IntPtr.Zero, ad = IntPtr.Zero, sal = IntPtr.Zero, dev = IntPtr.Zero, ctx = IntPtr.Zero, s5 = IntPtr.Zero, dup = IntPtr.Zero, tex = IntPtr.Zero;
        try {
            Guid g = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); C(CreateDXGIFactory1(ref g, out fab), "No se pudo abrir DXGI");
            OD od = new OD(); bool ok = false;
            for (uint a = 0; !ok && F<DEnum>(fab, 12)(fab, a, out ad) >= 0; a++) {
                for (uint o = 0; !ok && F<DEnum>(ad, 7)(ad, o, out sal) >= 0; o++) {
                    F<DDesc>(sal, 7)(sal, out od);
                    if (od.att != 0 && Rectangle.FromLTRB(od.r.l, od.r.t, od.r.r, od.r.b).Contains(donde)) ok = true; else Suelta(ref sal);
                }
                if (!ok) Suelta(ref ad);
            }
            if (!ok) throw new Exception("No encuentro la pantalla");
            C(D3D11CreateDevice(ad, 0, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, IntPtr.Zero, out ctx), "No se pudo abrir la gráfica");
            s5 = Q(sal, "80A07424-AB52-42EB-833C-0C42FD282D98");
            int hr = 0;
            for (int i = 0; i < 5; i++) { hr = F<DDup>(s5, 26)(s5, dev, 0, 2, new int[] { 10, 87 }, out dup); if (hr >= 0) break; Thread.Sleep(60); }
            C(hr, "Windows no deja capturar esta pantalla");
            DAcq acq = F<DAcq>(dup, 8); DHr suelta = F<DHr>(dup, 14); TD d = new TD(); bool hay = false; Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 700) {
                Info inf; IntPtr r; hr = acq(dup, 100, out inf, out r);
                if (hr == unchecked((int)0x887A0027)) { if (hay) break; continue; }
                C(hr, "La pantalla cambió durante la captura");
                IntPtr t = Q(r, "6f15aaf2-d208-4e89-9ab4-489535d34f9c"); F<DTex>(t, 10)(t, out d);
                if (tex == IntPtr.Zero) { TD s = new TD { w = d.w, h = d.h, mip = 1, arr = 1, fmt = d.fmt, sc = 1, usage = 3, cpu = 0x20000 }; C(F<DMk>(dev, 5)(dev, ref s, IntPtr.Zero, out tex), "Sin memoria para la captura"); }
                F<DCopy>(ctx, 47)(ctx, tex, t); hay = true; Suelta(ref t); Suelta(ref r); suelta(dup);
                if (inf.present != 0) break;
            }
            if (!hay) throw new Exception("La pantalla no dio ninguna imagen");
            Suelta(ref dup);
            MS m; C(F<DMap>(ctx, 14)(ctx, tex, 0, 1, 0, out m), "No se pudo leer la captura");
            Foto f = new Foto();
            try { f.Img = d.fmt == 10 ? Tono.DeHdr((byte*)m.p, (int)m.row, (int)d.w, (int)d.h, Win.BlancoSdr(od.name), out f.Nota) : Tono.DeSdr((byte*)m.p, (int)m.row, (int)d.w, (int)d.h, out f.Nota); }
            finally { F<DUn>(ctx, 15)(ctx, tex, 0); }
            if (od.rot == 2) f.Img.RotateFlip(RotateFlipType.Rotate90FlipNone); else if (od.rot == 3) f.Img.RotateFlip(RotateFlipType.Rotate180FlipNone); else if (od.rot == 4) f.Img.RotateFlip(RotateFlipType.Rotate270FlipNone);
            f.Zona = Rectangle.FromLTRB(od.r.l, od.r.t, od.r.r, od.r.b); return f;
        } finally { Suelta(ref tex); Suelta(ref dup); Suelta(ref s5); Suelta(ref ctx); Suelta(ref dev); Suelta(ref sal); Suelta(ref ad); Suelta(ref fab); }
    }
}

static unsafe class Tono {
    static float[] mitad; static byte[] gamma;
    static void Tablas() {
        if (mitad != null) return;
        float[] l = new float[65536];
        for (int h = 0; h < 65536; h++) { int e = (h >> 10) & 31, m = h & 1023; double v = e == 0 ? m * Math.Pow(2, -24) : e == 31 ? 0 : (1 + m / 1024.0) * Math.Pow(2, e - 15); l[h] = (float)((h >> 15) == 1 ? -v : v); }
        gamma = new byte[16385]; for (int i = 0; i <= 16384; i++) { double v = i / 16384.0; v = v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055; gamma[i] = (byte)(v * 255 + 0.5); }
        mitad = l;
    }
    public static Bitmap DeSdr(byte* p, int fila, int w, int h, out string nota) {
        Bitmap b = new Bitmap(w, h, PixelFormat.Format24bppRgb); BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, b.PixelFormat);
        for (int y = 0; y < h; y++) { byte* s = p + (long)y * fila, q = (byte*)d.Scan0 + (long)y * d.Stride; for (int x = 0; x < w; x++) { q[x * 3] = s[x * 4]; q[x * 3 + 1] = s[x * 4 + 1]; q[x * 3 + 2] = s[x * 4 + 2]; } }
        b.UnlockBits(d); nota = "SDR"; return b;
    }
    // 1,0 = blanco normal de Windows. Lo que no pasa de ahí sale idéntico; lo que pasa se comprime sin quemarse.
    public static Bitmap DeHdr(byte* p, int fila, int w, int h, double blanco, out string nota) {
        Tablas(); float esc = (float)(80 / blanco); float[] T = mitad; byte[] G = gamma;
        int[] hist = new int[2048]; int total = 0, sobre = 0;
        for (int y = 0; y < h; y += 3) { ushort* s = (ushort*)(p + (long)y * fila); for (int x = 0; x < w; x += 3) { float mx = Math.Max(T[s[x * 4]], Math.Max(T[s[x * 4 + 1]], T[s[x * 4 + 2]])) * esc; hist[Math.Min(2047, Math.Max(0, (int)(mx * 32)))]++; total++; if (mx > 1.02f) sobre++; } }
        int ac = 0, k = 2047; int lim = Math.Max(1, total / 2000); while (k > 0 && (ac += hist[k]) < lim) k--;
        float pico = (k + 1) / 32f; bool hdr = pico > 1.07f && sobre > total / 5000;
        float parte = Math.Min(1f, sobre / (float)total / 0.30f), codo = 0.80f - 0.45f * parte, razon = (pico - codo) / (1 - codo);
        Bitmap b = new Bitmap(w, h, PixelFormat.Format24bppRgb); BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, b.PixelFormat);
        byte* d0 = (byte*)d.Scan0; int paso = d.Stride;
        Parallel.For(0, h, delegate(int y) {
            ushort* s = (ushort*)(p + (long)y * fila); byte* q = d0 + (long)y * paso;
            for (int x = 0; x < w; x++, s += 4, q += 3) {
                float r = T[s[0]] * esc, g = T[s[1]] * esc, a = T[s[2]] * esc;
                float mn = Math.Min(r, Math.Min(g, a));
                if (mn < 0) { float Y = 0.2126f * r + 0.7152f * g + 0.0722f * a; if (Y <= 0) { r = g = a = 0; } else { float t = Y / (Y - mn); r = Y + (r - Y) * t; g = Y + (g - Y) * t; a = Y + (a - Y) * t; } }
                if (hdr) { float mx = Math.Max(r, Math.Max(g, a)); if (mx > codo) { float u = Math.Min(1f, (mx - codo) / (pico - codo)); float n = codo + (1 - codo) * razon * u / (1 + (razon - 1) * u); float z = n / mx; r *= z; g *= z; a *= z; } }
                q[0] = G[(int)(Math.Min(1f, Math.Max(0f, a)) * 16384)]; q[1] = G[(int)(Math.Min(1f, Math.Max(0f, g)) * 16384)]; q[2] = G[(int)(Math.Min(1f, Math.Max(0f, r)) * 16384)];
            }
        });
        b.UnlockBits(d); nota = string.Format(CultureInfo.InvariantCulture, "HDR, blanco {0:0} nits, pico {1:0} nits, {2:0.0} % por encima, compresion {3}", blanco, pico * blanco, 100.0 * sobre / total, hdr ? "si" : "no"); return b;
    }
}

// Pantalla congelada para elegir una zona.
class Selector : Form {
    Bitmap img, osc; Point ini; Rectangle sel; bool arr; public Rectangle Elegida;
    public Selector(Foto f) {
        img = f.Img; osc = new Bitmap(img); using (Graphics g = Graphics.FromImage(osc)) using (Brush b = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillRectangle(b, 0, 0, osc.Width, osc.Height);
        AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Bounds = f.Zona; TopMost = true; ShowInTaskbar = false; DoubleBuffered = true; Cursor = Cursors.Cross; KeyPreview = true; Text = "Captura HDR";
    }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); Win.SetForegroundWindow(Handle); }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.InterpolationMode = InterpolationMode.NearestNeighbor; g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(osc, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel); g.CompositingMode = CompositingMode.SourceOver;
        string t = "Arrastra para elegir la zona  ·  Intro: pantalla entera  ·  Esc: cancelar"; Point pt = new Point(24, 24);
        if (sel.Width > 0 && sel.Height > 0) { g.DrawImage(img, sel, sel, GraphicsUnit.Pixel); using (Pen p = new Pen(Color.FromArgb(0, 170, 255), 2)) g.DrawRectangle(p, sel); t = sel.Width + " × " + sel.Height; pt = new Point(sel.X, sel.Y > 34 ? sel.Y - 32 : sel.Y + 6); }
        using (Font f = new Font("Segoe UI", 11)) { Size z = TextRenderer.MeasureText(t, f); using (Brush b = new SolidBrush(Color.FromArgb(200, 20, 20, 20))) g.FillRectangle(b, pt.X, pt.Y, z.Width + 10, z.Height + 6); TextRenderer.DrawText(g, t, f, new Point(pt.X + 5, pt.Y + 3), Color.White); }
    }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { arr = true; ini = e.Location; sel = Rectangle.Empty; Invalidate(); } else Cierra(false); }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (!arr) return; Rectangle v = sel;
        sel = Rectangle.Intersect(Rectangle.FromLTRB(Math.Min(ini.X, e.X), Math.Min(ini.Y, e.Y), Math.Max(ini.X, e.X), Math.Max(ini.Y, e.Y)), new Rectangle(0, 0, img.Width, img.Height));
        if (v.IsEmpty) { Invalidate(); return; }
        Rectangle z = Rectangle.Union(v, sel); z.Inflate(4, 40); z.Width += 180; Invalidate(z);
    }
    protected override void OnMouseUp(MouseEventArgs e) { if (!arr || e.Button != MouseButtons.Left) return; arr = false; if (sel.Width > 4 && sel.Height > 4) { Elegida = sel; Cierra(true); } else { sel = Rectangle.Empty; Invalidate(); } }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Cierra(false); else if (e.KeyCode == Keys.Enter) { Elegida = new Rectangle(0, 0, img.Width, img.Height); Cierra(true); } }
    void Cierra(bool ok) { DialogResult = ok ? DialogResult.OK : DialogResult.Cancel; }
    protected override void Dispose(bool d) { if (d) osc.Dispose(); base.Dispose(d); }
}

// Aviso pequeño abajo a la derecha. No quita el foco al juego y no sale en las capturas.
class Aviso : Form {
    static Aviso actual; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80 | 0x8; return c; } }
    public static void Muestra(Image mini, string texto, string fichero, Rectangle pantalla) {
        if (actual != null) actual.Close(); Aviso a = new Aviso(); actual = a; int alto = 0;
        a.AutoScaleMode = AutoScaleMode.None; a.FormBorderStyle = FormBorderStyle.None; a.StartPosition = FormStartPosition.Manual; a.ShowInTaskbar = false; a.BackColor = Color.FromArgb(32, 32, 32);
        EventHandler clic = delegate { if (fichero != null) Process.Start("explorer.exe", "/select,\"" + fichero + "\""); a.Close(); };
        if (mini != null) { alto = mini.Height; PictureBox p = new PictureBox { Image = mini, Bounds = new Rectangle(8, 8, 304, alto), SizeMode = PictureBoxSizeMode.CenterImage, Cursor = Cursors.Hand }; p.Click += clic; a.Controls.Add(p); alto += 8; }
        Label l = new Label { Text = texto, ForeColor = Color.White, Font = new Font("Segoe UI", 9.5f), Bounds = new Rectangle(8, alto + 8, 304, 44), TextAlign = ContentAlignment.MiddleLeft, Cursor = Cursors.Hand }; l.Click += clic; a.Controls.Add(l);
        a.Bounds = new Rectangle(pantalla.Right - 344, pantalla.Bottom - alto - 60 - 72, 320, alto + 60);
        a.t.Interval = 3500; a.t.Tick += delegate { a.Close(); }; a.FormClosed += delegate { a.t.Dispose(); if (mini != null) mini.Dispose(); if (actual == a) actual = null; };
        a.Show(); Win.SetWindowDisplayAffinity(a.Handle, 0x11); a.t.Start();
    }
}

class App : Form {
    NotifyIcon icono = new NotifyIcon(); string ini = Path.Combine(Application.StartupPath, "CapturaHDR.ini"); bool ocupado;
    string carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Capturas HDR"); bool guardar = true, copiar = true, sonido = true;
    string[] teclas = { "Ctrl+PrintScreen", "Shift+PrintScreen", "Ctrl+Shift+PrintScreen" }; static readonly string[] claves = { "tecla_zona", "tecla_pantalla", "tecla_ventana" }, nombres = { "Zona", "Pantalla entera", "Ventana activa" };
    string Enlace { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Captura HDR.lnk"); } }

    public App() {
        ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Minimized; Text = "Captura HDR"; Lee();
        IntPtr h = Handle; List<string> mal = new List<string>();
        for (int i = 0; i < 3; i++) if (!Registra(i)) mal.Add(Bonita(teclas[i]));
        icono.Icon = Dibuja(); icono.Text = "Captura HDR"; icono.ContextMenuStrip = new ContextMenuStrip(); icono.ContextMenuStrip.Opening += delegate { Menu_(); }; Menu_(); icono.Visible = true;
        icono.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Luego(0); };
        if (mal.Count > 0) Dice("Otro programa ya usa " + string.Join(" y ", mal.ToArray()) + ". Cámbiala en CapturaHDR.ini.");
        else Dice(Bonita(teclas[0]) + ": zona\n" + Bonita(teclas[1]) + ": pantalla entera");
    }
    protected override void SetVisibleCore(bool v) { base.SetVisibleCore(false); }
    void Dice(string t) { Aviso.Muestra(null, t, null, Screen.PrimaryScreen.Bounds); }
    static string Bonita(string t) { return t.Replace("PrintScreen", "Impr Pant").Replace("Shift", "Mayús"); }
    bool Registra(int i) {
        uint m = 0x4000, vk = 0;
        foreach (string x in teclas[i].Split('+')) { string p = x.Trim().ToLowerInvariant(); if (p == "ctrl") m |= 2; else if (p == "shift" || p == "mayús" || p == "mayus") m |= 4; else if (p == "alt") m |= 1; else if (p == "win") m |= 8; else { Keys k; if (Enum.TryParse<Keys>(x.Trim(), true, out k)) vk = (uint)k; } }
        return vk != 0 && Win.RegisterHotKey(Handle, 10 + i, m, vk);
    }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x312) Haz(m.WParam.ToInt32() - 10); base.WndProc(ref m); }
    void Luego(int modo) { System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 350 }; t.Tick += delegate { t.Dispose(); Haz(modo); }; t.Start(); }
    void Menu_() {
        ToolStripItemCollection c = icono.ContextMenuStrip.Items; c.Clear();
        for (int i = 0; i < 3; i++) { int k = i; ToolStripMenuItem x = new ToolStripMenuItem(nombres[i]); x.ShortcutKeyDisplayString = Bonita(teclas[i]); x.Click += delegate { Luego(k); }; if (i < 2) c.Add(x); else { x.Enabled = false; c.Add(x); } }
        c.Add(new ToolStripSeparator());
        c.Add("Abrir la carpeta", null, delegate { Directory.CreateDirectory(carpeta); Process.Start("explorer.exe", "\"" + carpeta + "\""); });
        c.Add("Cambiar la carpeta…", null, delegate { using (FolderBrowserDialog d = new FolderBrowserDialog { SelectedPath = carpeta }) if (d.ShowDialog() == DialogResult.OK) { carpeta = d.SelectedPath; Escribe(); } });
        Marca(c, "Guardar en la carpeta", guardar, delegate { guardar = !guardar; if (!guardar) copiar = true; Escribe(); });
        Marca(c, "Copiar al portapapeles", copiar, delegate { copiar = !copiar; if (!copiar) guardar = true; Escribe(); });
        Marca(c, "Sonido", sonido, delegate { sonido = !sonido; Escribe(); });
        Marca(c, "Iniciar con Windows", File.Exists(Enlace), delegate { try { if (File.Exists(Enlace)) File.Delete(Enlace); else { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic l = sh.CreateShortcut(Enlace); l.TargetPath = Application.ExecutablePath; l.WorkingDirectory = Application.StartupPath; l.Save(); } } catch (Exception e) { Dice(e.Message); } });
        c.Add(new ToolStripSeparator()); c.Add("Salir", null, delegate { Application.Exit(); });
    }
    static void Marca(ToolStripItemCollection c, string t, bool v, EventHandler h) { ToolStripMenuItem x = new ToolStripMenuItem(t, null, h); x.Checked = v; c.Add(x); }
    void Haz(int modo) {
        if (ocupado || modo < 0 || modo > 2) return; ocupado = true; Bitmap final = null;
        try {
            IntPtr antes = Win.GetForegroundWindow(); Rectangle v = Rectangle.Empty; Point p = Cursor.Position;
            if (modo == 2) { v = Ventana(antes); if (v.IsEmpty) throw new Exception("No hay ninguna ventana activa"); p = Centro(v); }
            Foto f = Pantalla.Captura(p);
            using (f.Img) {
                Rectangle r = new Rectangle(0, 0, f.Img.Width, f.Img.Height);
                if (modo == 0) { using (Selector s = new Selector(f)) { bool ok = s.ShowDialog() == DialogResult.OK; Win.SetForegroundWindow(antes); if (!ok) return; r = s.Elegida; } }
                if (modo == 2) { v.Offset(-f.Zona.X, -f.Zona.Y); r.Intersect(v); }
                final = f.Img.Clone(r, PixelFormat.Format24bppRgb);
            }
            Entrega(final, f.Zona);
        } catch (Exception e) { if (final != null) final.Dispose(); Dice("No se ha podido capturar: " + e.Message); } finally { ocupado = false; }
    }
    public static Rectangle Ventana(IntPtr h) { Win.RECT r; if (h == IntPtr.Zero || Win.DwmGetWindowAttribute(h, 9, out r, 16) != 0) return Rectangle.Empty; return Rectangle.FromLTRB(r.l, r.t, r.r, r.b); }
    public static Point Centro(Rectangle v) { Rectangle s = Screen.FromRectangle(v).Bounds; s.Intersect(v); return new Point(s.X + s.Width / 2, s.Y + s.Height / 2); }
    void Entrega(Bitmap b, Rectangle zona) {
        string dir = carpeta; bool g = guardar, c = copiar;
        if (sonido) System.Media.SystemSounds.Asterisk.Play();
        double k = Math.Min(304.0 / b.Width, 200.0 / b.Height); Bitmap mini = new Bitmap(Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k)));
        using (Graphics x = Graphics.FromImage(mini)) { x.InterpolationMode = InterpolationMode.HighQualityBicubic; x.DrawImage(b, 0, 0, mini.Width, mini.Height); }
        ThreadPool.QueueUserWorkItem(delegate {
            string ruta = null, fallo = null; MemoryStream ms = new MemoryStream();
            try { b.Save(ms, ImageFormat.Png); if (g) { Directory.CreateDirectory(dir); string n = Path.Combine(dir, "Captura " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss")); ruta = n + ".png"; for (int i = 2; File.Exists(ruta); i++) ruta = n + " (" + i + ").png"; File.WriteAllBytes(ruta, ms.ToArray()); } } catch (Exception e) { fallo = e.Message; ruta = null; }
            BeginInvoke((MethodInvoker)delegate {
                bool cop = false; if (c) try { ms.Position = 0; DataObject d = new DataObject(); d.SetData("PNG", false, ms); d.SetImage(b); Clipboard.SetDataObject(d, true, 8, 80); cop = true; } catch (Exception e) { fallo = "portapapeles ocupado. " + e.Message; }
                string t = fallo != null ? "Error: " + fallo : ruta != null && cop ? "Guardada y copiada" : cop ? "Copiada" : "Guardada";
                Aviso.Muestra(mini, t, ruta, zona); b.Dispose(); ms.Dispose();
            });
        });
    }
    void Lee() {
        try { if (File.Exists(ini)) foreach (string l in File.ReadAllLines(ini)) { int i = l.IndexOf('='); if (i < 1 || l.StartsWith("#")) continue; string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim(); int q = Array.IndexOf(claves, k); if (q >= 0) teclas[q] = v; else if (k == "carpeta" && v != "") carpeta = v; else if (k == "guardar") guardar = v == "si"; else if (k == "copiar") copiar = v == "si"; else if (k == "sonido") sonido = v == "si"; } else Escribe(); } catch { }
        if (!guardar && !copiar) copiar = true;
    }
    void Escribe() {
        try { File.WriteAllLines(ini, new string[] { "# Teclas: Ctrl, Shift, Alt, Win + una tecla (PrintScreen, F9, S...). Reinicia el programa al cambiarlas.", claves[0] + "=" + teclas[0], claves[1] + "=" + teclas[1], claves[2] + "=" + teclas[2], "carpeta=" + carpeta, "guardar=" + (guardar ? "si" : "no"), "copiar=" + (copiar ? "si" : "no"), "sonido=" + (sonido ? "si" : "no") }, Encoding.UTF8); } catch (Exception e) { Dice("No puedo guardar los ajustes: " + e.Message); }
    }
    static Icon Dibuja() {
        using (Bitmap b = new Bitmap(32, 32)) { using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; using (Brush f = new LinearGradientBrush(new Rectangle(0, 0, 32, 32), Color.FromArgb(255, 150, 40), Color.FromArgb(70, 90, 255), 45f)) { g.FillRectangle(f, 1, 8, 30, 20); g.FillRectangle(f, 10, 4, 12, 6); } g.FillEllipse(Brushes.White, 9, 11, 14, 14); g.FillEllipse(Brushes.Black, 12, 14, 8, 8); } return Icon.FromHandle(b.GetHicon()); }
    }
    protected override void Dispose(bool d) { if (d) { icono.Visible = false; icono.Dispose(); for (int i = 0; i < 3; i++) Win.UnregisterHotKey(Handle, 10 + i); } base.Dispose(d); }

    [STAThread] static int Main(string[] a) {
        Win.SetProcessDpiAwarenessContext((IntPtr)(-4));
        if (a.Length == 2 && (a[0] == "--pantalla" || a[0] == "--ventana")) { // uso desde la consola: CapturaHDR.exe --pantalla salida.png
            Stopwatch sw = Stopwatch.StartNew();
            try { Rectangle v = Ventana(Win.GetForegroundWindow()); bool ven = a[0] == "--ventana" && !v.IsEmpty; Foto f = Pantalla.Captura(ven ? Centro(v) : Cursor.Position); long t = sw.ElapsedMilliseconds; Rectangle r = new Rectangle(0, 0, f.Img.Width, f.Img.Height); if (ven) { v.Offset(-f.Zona.X, -f.Zona.Y); r.Intersect(v); } using (Bitmap b = f.Img.Clone(r, f.Img.PixelFormat)) b.Save(a[1], ImageFormat.Png); File.WriteAllText(a[1] + ".txt", f.Nota + ", " + t + " ms"); return 0; } catch (Exception e) { File.WriteAllText(a[1] + ".txt", "ERROR " + e); return 1; }
        }
        bool nuevo; using (Mutex m = new Mutex(true, "CapturaHDR-unica", out nuevo)) { if (!nuevo) return 0; Application.EnableVisualStyles(); App x = new App(); Application.Run(); x.Dispose(); } return 0;
    }
}
