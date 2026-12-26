// Bloc-notes TDAH 89 : un tableau blanc tout simple pour Windows.
// Tout est dans ce fichier. Compilation : voir compiler.bat
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Bloc-notes TDAH 89")]
[assembly: AssemblyProduct("Bloc-notes TDAH 89")]
[assembly: AssemblyVersion("1.3.0.0")]

namespace BlocNotesTdah89
{
    // ----- Ce qui est enregistre -----
    public class Note
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float W { get; set; }
        public float H { get; set; }
        public string Texte { get; set; }
        public int Couleur { get; set; }
        public string Date { get; set; }   // creation, AAAA-MM-JJ HH:MM:SS
    }

    public class Trait
    {
        public List<float> Points { get; set; }
    }

    public class Tableau
    {
        public List<Note> Notes { get; set; }
        public List<Trait> Traits { get; set; }
        public Tableau() { Notes = new List<Note>(); Traits = new List<Trait>(); }
    }

    // ----- Lecture et ecriture sur le disque -----
    public class Stockage
    {
        public readonly string Dossier, Fichier, Copie, Dictee;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public Stockage(string dossier)
        {
            Dossier = dossier;
            Fichier = Path.Combine(dossier, "tableau.json");
            Copie = Path.Combine(dossier, "tableau-precedent.json");
            Dictee = Path.Combine(dossier, "a-ajouter.txt");
            Directory.CreateDirectory(dossier);
        }

        public string EnTexte(Tableau t) { return json.Serialize(t); }

        public Tableau DepuisTexte(string s)
        {
            Tableau t = json.Deserialize<Tableau>(s);
            if (t == null) throw new InvalidDataException("Fichier vide");
            if (t.Notes == null) t.Notes = new List<Note>();
            if (t.Traits == null) t.Traits = new List<Trait>();
            t.Notes.RemoveAll(n => n == null);
            t.Traits.RemoveAll(r => r == null || r.Points == null || r.Points.Count < 4);
            foreach (Note n in t.Notes) if (n.Texte == null) n.Texte = "";
            return t;
        }

        public static string Jour(DateTime d) { return d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }

        // Les notes faites avant la version 1.2 n'ont pas de date : on prend celle du fichier.
        static Tableau Dater(Tableau t, string fichier)
        {
            string jour = Jour(File.GetLastWriteTime(fichier));
            foreach (Note n in t.Notes) if (string.IsNullOrEmpty(n.Date)) n.Date = jour;
            return t;
        }

        public Tableau Charger(out string avertissement)
        {
            avertissement = null;
            if (!File.Exists(Fichier) && !File.Exists(Copie)) return new Tableau();
            if (File.Exists(Fichier))
            {
                try { return Dater(DepuisTexte(File.ReadAllText(Fichier, Encoding.UTF8)), Fichier); }
                catch (IOException) { throw; }
                catch (UnauthorizedAccessException) { throw; }
                catch (Exception)
                {
                    // On ne jette jamais un fichier illisible : on le met de cote.
                    string cote = Path.Combine(Dossier, "tableau-illisible-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
                    File.Move(Fichier, cote);
                    avertissement = "Le fichier du tableau était abîmé. Il est gardé de côté sous le nom " + Path.GetFileName(cote) + ".";
                }
            }
            if (File.Exists(Copie))
            {
                try
                {
                    Tableau t = Dater(DepuisTexte(File.ReadAllText(Copie, Encoding.UTF8)), Copie);
                    avertissement = (avertissement ?? "Le fichier du tableau manquait.") + "\n\nLa version précédente a été reprise.";
                    return t;
                }
                catch (Exception) { }
            }
            return new Tableau();
        }

        public void Enregistrer(Tableau t)
        {
            string tmp = Fichier + ".tmp";
            File.WriteAllText(tmp, EnTexte(t), new UTF8Encoding(false));
            if (File.Exists(Fichier)) File.Replace(tmp, Fichier, Copie);
            else File.Move(tmp, Fichier);
        }

        // Les textes deposes dans a-ajouter.txt deviennent des notes.
        // Une ligne vide separe deux notes.
        // La date est celle du depot, meme si le programme n'est ouvert que plus tard.
        public List<string> PrendreDictee(out string jour)
        {
            jour = null;
            var res = new List<string>();
            string pris = Dictee + ".lu";
            if (!File.Exists(pris))
            {
                if (!File.Exists(Dictee) || new FileInfo(Dictee).Length == 0) return res;
                // Laisse a l'autre programme le temps de finir d'ecrire.
                if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(Dictee)).TotalSeconds < 1) return res;
                File.Move(Dictee, pris);
            }
            jour = Jour(File.GetLastWriteTime(pris));
            var bloc = new StringBuilder();
            foreach (string ligne in File.ReadAllLines(pris, Encoding.UTF8))
            {
                if (ligne.Trim().Length == 0)
                {
                    if (bloc.Length > 0) { res.Add(bloc.ToString()); bloc.Length = 0; }
                }
                else
                {
                    if (bloc.Length > 0) bloc.Append("\r\n");
                    bloc.Append(ligne.TrimEnd(new char[] { ' ', '\t' }));
                }
            }
            if (bloc.Length > 0) res.Add(bloc.ToString());
            return res;
        }

        public void DicteeEnregistree()
        {
            string pris = Dictee + ".lu";
            if (File.Exists(pris)) File.Delete(pris);
        }
    }

    static class Natif
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        static bool Windows { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

        public static void Nettete() { if (Windows) SetProcessDPIAware(); }

        // Touche Windows + H : la dictee integree a Windows.
        public static void Dictee()
        {
            if (!Windows) return;
            keybd_event(0x5B, 0, 1, UIntPtr.Zero);
            keybd_event(0x48, 0, 0, UIntPtr.Zero);
            keybd_event(0x48, 0, 2, UIntPtr.Zero);
            keybd_event(0x5B, 0, 3, UIntPtr.Zero);
        }
    }

    class Toile : Control
    {
        public Toile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        }
    }

    public class Fenetre : Form
    {
        static readonly Color[] Fonds = {
            Color.FromArgb(255, 226, 110), Color.FromArgb(255, 183, 178),
            Color.FromArgb(172, 224, 178), Color.FromArgb(168, 212, 250) };
        static readonly string[] NomsCouleurs = { "Jaune", "Rose", "Vert", "Bleu" };
        static readonly Color Encre = Color.FromArgb(28, 30, 36);
        const float LargeurNote = 220, HauteurNote = 110, Marge = 12, Croix = 24;

        readonly Stockage stock;
        Tableau tab;
        readonly Toile toile = new Toile();
        readonly TextBox saisie = new TextBox();
        readonly Label etat = new Label();
        readonly Button bStylo = new Button(), bGomme = new Button(), bAnnuler = new Button();
        readonly List<Button> bCouleurs = new List<Button>();
        readonly System.Windows.Forms.Timer minuteur = new System.Windows.Forms.Timer();
        readonly List<string> historique = new List<string>();
        readonly float ecran;      // agrandissement de l'affichage Windows

        float zoom = 1, vueX = -40, vueY = -40;
        int couleur = 0;
        bool stylo, gomme, modifie, pretSaisie, anciennesDabord = true;
        DateTime derniereModif;
        Note choisie, editee;
        Trait enCours;
        string geste;              // "vue", "note", "taille", "trait", "gomme"
        string avant;              // etat avant le geste, pour Annuler
        bool bouge;
        Point depart;
        float dx, dy;

        float Ech { get { return zoom * ecran; } }

        public Fenetre(Stockage s, Tableau t)
        {
            stock = s; tab = t;
            using (Graphics g = CreateGraphics()) ecran = Math.Max(1f, g.DpiX / 96f);
            Text = "Bloc-notes TDAH 89";
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(P(1100), P(700));
            MinimumSize = new Size(P(560), P(360));
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            var barre = new FlowLayoutPanel {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.White, Padding = new Padding(P(8), P(6), P(8), P(6)) };
            barre.Controls.Add(Bouton(new Button(), "Nouvelle note", 126, (o, e) => NouvelleAuCentre()));
            Button dicter = Bouton(new Button(), "Dicter", 80, (o, e) => Dicter());
            dicter.BackColor = Encre; dicter.ForeColor = Color.White;
            barre.Controls.Add(dicter);
            barre.Controls.Add(Bouton(bStylo, "Dessiner", 90, (o, e) => ChoisirOutil(!stylo, false)));
            barre.Controls.Add(Bouton(bGomme, "Gomme", 80, (o, e) => ChoisirOutil(false, !gomme)));
            for (int i = 0; i < Fonds.Length; i++)
            {
                int c = i;
                Button b = Bouton(new Button(), "", 36, (o, e) => ChoisirCouleur(c));
                b.BackColor = Fonds[i];
                b.AccessibleName = NomsCouleurs[i];
                bCouleurs.Add(b); barre.Controls.Add(b);
            }
            barre.Controls.Add(Bouton(bAnnuler, "Annuler", 82, (o, e) => Annuler()));
            barre.Controls.Add(Bouton(new Button(), "Tri date", 78, (o, e) => Trier(false)));
            barre.Controls.Add(Bouton(new Button(), "Tri couleur", 94, (o, e) => Trier(true)));
            barre.Controls.Add(Bouton(new Button(), "Tout voir", 88, (o, e) => ToutVoir()));
            etat.AutoSize = true; etat.ForeColor = Color.FromArgb(90, 94, 104);
            etat.Margin = new Padding(P(10), P(10), 0, 0);
            etat.Text = "Enregistré";
            barre.Controls.Add(etat);

            toile.Dock = DockStyle.Fill;
            toile.BackColor = Color.FromArgb(250, 250, 248);
            toile.TabStop = true;
            saisie.Multiline = true; saisie.BorderStyle = BorderStyle.None; saisie.Visible = false;
            saisie.AcceptsReturn = true; saisie.ForeColor = Encre;
            saisie.TextChanged += (o, e) => {
                if (pretSaisie && editee != null) { editee.Texte = saisie.Text; Ajuster(editee); PlacerSaisie(); Modifie(); }
            };
            saisie.MouseWheel += (o, e) => { ((HandledMouseEventArgs)e).Handled = true; };
            toile.Controls.Add(saisie);
            Controls.Add(toile); Controls.Add(barre);

            toile.Paint += (o, e) => Dessiner(e.Graphics);
            toile.MouseDown += Appui;
            toile.MouseMove += Deplace;
            toile.MouseUp += Relache;
            toile.MouseDoubleClick += DoubleClic;
            toile.MouseWheel += Molette;
            toile.Resize += (o, e) => PlacerSaisie();
            minuteur.Interval = 400;
            minuteur.Tick += (o, e) => Entretien();
            minuteur.Start();
            ChoisirCouleur(0); MajAnnuler();
            Shown += (o, e) => { if (tab.Notes.Count + tab.Traits.Count > 0) ToutVoir(); toile.Focus(); };
        }

        int P(float v) { return (int)Math.Round(v * ecran); }

        Button Bouton(Button b, string texte, int largeur, EventHandler clic)
        {
            b.Text = texte; b.Size = new Size(P(largeur), P(36));
            b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = Color.FromArgb(205, 207, 212);
            b.BackColor = Color.White; b.ForeColor = Encre;
            b.Margin = new Padding(P(3)); b.Click += clic;
            return b;
        }

        // ----- Coordonnees -----
        PointF VersTableau(Point p) { return new PointF(p.X / Ech + vueX, p.Y / Ech + vueY); }
        RectangleF VersEcran(Note n) { return new RectangleF((n.X - vueX) * Ech, (n.Y - vueY) * Ech, n.W * Ech, n.H * Ech); }
        Font Police(float ech) { return new Font("Segoe UI", Math.Max(1f, 16 * ech), GraphicsUnit.Pixel); }

        Note NoteSous(PointF p)
        {
            for (int i = tab.Notes.Count - 1; i >= 0; i--)
            {
                Note n = tab.Notes[i];
                if (new RectangleF(n.X, n.Y, n.W, n.H).Contains(p)) return n;
            }
            return null;
        }

        // La note grandit avec son texte, elle ne coupe jamais rien.
        void Ajuster(Note n)
        {
            using (Font f = Police(1))
            {
                Size t = TextRenderer.MeasureText(n.Texte + " ", f, new Size((int)(n.W - 2 * Marge), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
                n.H = Math.Max(n.H, t.Height + Marge + Croix + 14);
            }
        }

        // ----- Affichage -----
        void Dessiner(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (tab.Notes.Count + tab.Traits.Count == 0 && enCours == null)
            {
                using (var f = new Font("Segoe UI", 15f))
                    TextRenderer.DrawText(g, "Double-clique n'importe où pour écrire une note.", f, toile.ClientRectangle,
                        Color.FromArgb(110, 114, 124), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            }
            using (Font f = Police(Ech))
            using (var petite = new Font("Segoe UI", Math.Max(1f, 11f * Ech), GraphicsUnit.Pixel))
            using (var croix = new Pen(Color.FromArgb(150, Encre), Math.Max(1f, 1.6f * Ech)))
            using (var bord = new Pen(Encre, 2f * ecran))
                foreach (Note n in tab.Notes)
                {
                    RectangleF r = VersEcran(n);
                    if (!r.IntersectsWith(toile.ClientRectangle)) continue;
                    using (var fond = new SolidBrush(Fonds[Math.Abs(n.Couleur) % Fonds.Length])) g.FillRectangle(fond, r);
                    if (n == choisie) g.DrawRectangle(bord, r.X, r.Y, r.Width, r.Height);
                    RectangleF c = ZoneCroix(n);
                    float m = 8 * Ech;
                    g.DrawLine(croix, c.Left + m, c.Top + m, c.Right - m, c.Bottom - m);
                    g.DrawLine(croix, c.Left + m, c.Bottom - m, c.Right - m, c.Top + m);
                    g.DrawLine(croix, r.Right - 12 * Ech, r.Bottom - 4 * Ech, r.Right - 4 * Ech, r.Bottom - 12 * Ech);
                    TextRenderer.DrawText(g, DateLisible(n.Date), petite,
                        Rectangle.Round(new RectangleF(r.X + Marge * Ech, r.Y, r.Width - (Marge + Croix) * Ech, Croix * Ech)),
                        Color.FromArgb(88, 90, 98), TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.PreserveGraphicsClipping);
                    if (n != editee)
                        TextRenderer.DrawText(g, n.Texte, f, ZoneTexte(n), Encre,
                            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
                }
            // Les traits passent au-dessus, pour pouvoir entourer une note.
            using (var p = new Pen(Color.FromArgb(196, 60, 40), Math.Max(1f, 3.5f * Ech)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                foreach (Trait t in tab.Traits) DessinerTrait(g, p, t);
                if (enCours != null) DessinerTrait(g, p, enCours);
            }
        }

        static string DateLisible(string jour)
        {
            DateTime d;
            return DateTime.TryParseExact(jour, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                ? d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "";
        }

        void DessinerTrait(Graphics g, Pen p, Trait t)
        {
            int n = t.Points.Count / 2;
            if (n < 2) return;
            var pts = new PointF[n];
            for (int i = 0; i < n; i++) pts[i] = new PointF((t.Points[2 * i] - vueX) * Ech, (t.Points[2 * i + 1] - vueY) * Ech);
            g.DrawLines(p, pts);
        }

        RectangleF ZoneCroix(Note n)
        {
            RectangleF r = VersEcran(n);
            return new RectangleF(r.Right - Croix * Ech, r.Top, Croix * Ech, Croix * Ech);
        }

        Rectangle ZoneTexte(Note n)
        {
            RectangleF r = VersEcran(n);
            return Rectangle.Round(new RectangleF(r.X + Marge * Ech, r.Y + Croix * Ech,
                r.Width - 2 * Marge * Ech, r.Height - (Croix + Marge) * Ech));
        }

        void PlacerSaisie()
        {
            if (editee != null) saisie.Bounds = ZoneTexte(editee);
            toile.Invalidate();
        }

        // ----- Actions -----
        void Memoriser(string s)
        {
            historique.Add(s);
            if (historique.Count > 100) historique.RemoveAt(0);
            MajAnnuler();
        }

        void MajAnnuler() { bAnnuler.Enabled = historique.Count > 0; }

        void Annuler()
        {
            FinirSaisie();
            if (historique.Count == 0) return;
            tab = stock.DepuisTexte(historique[historique.Count - 1]);
            historique.RemoveAt(historique.Count - 1);
            choisie = null; MajAnnuler(); Modifie(); toile.Focus();
        }

        void Modifie()
        {
            modifie = true; derniereModif = DateTime.UtcNow;
            etat.Text = "Enregistrement...";
            toile.Invalidate();
        }

        Note Creer(float x, float y, string texte)
        {
            var n = new Note { X = x, Y = y, W = LargeurNote, H = HauteurNote, Texte = texte, Couleur = couleur, Date = Stockage.Jour(DateTime.Now) };
            Ajuster(n); tab.Notes.Add(n);
            return n;
        }

        // Premiere place libre dans la partie visible, puis en dessous.
        PointF PlaceLibre()
        {
            float pas = 20, l = toile.Width / Ech;
            float x0 = vueX + pas, y0 = vueY + pas;
            int colonnes = Math.Max(1, (int)((l - pas) / (LargeurNote + pas)));
            for (int i = 0; i < 4000; i++)
            {
                float x = x0 + (i % colonnes) * (LargeurNote + pas), y = y0 + (i / colonnes) * (HauteurNote + pas);
                var r = new RectangleF(x, y, LargeurNote, HauteurNote);
                if (!tab.Notes.Exists(n => new RectangleF(n.X, n.Y, n.W, n.H).IntersectsWith(r))) return new PointF(x, y);
            }
            return new PointF(x0, y0);
        }

        void NouvelleAuCentre()
        {
            FinirSaisie(); ChoisirOutil(false, false);
            PointF p = PlaceLibre();
            Memoriser(stock.EnTexte(tab));
            Editer(Creer(p.X, p.Y, ""), false);
        }

        void Dicter()
        {
            // Si une note est ouverte, on dicte dedans. Sinon on en cree une.
            if (editee == null) NouvelleAuCentre();
            saisie.Focus();
            BeginInvoke((Action)Natif.Dictee);
        }

        void Editer(Note n, bool memoriser)
        {
            FinirSaisie();
            if (memoriser) Memoriser(stock.EnTexte(tab));
            editee = choisie = n;
            RendreVisible(n);
            pretSaisie = false;
            saisie.Font = Police(Ech);
            saisie.BackColor = Fonds[Math.Abs(n.Couleur) % Fonds.Length];
            saisie.Text = n.Texte;
            saisie.Visible = true; PlacerSaisie();
            saisie.SelectionStart = saisie.TextLength;
            pretSaisie = true; saisie.Focus();
        }

        void RendreVisible(Note n)
        {
            float l = toile.Width / Ech, h = toile.Height / Ech;
            if (n.X + n.W > vueX + l) vueX = n.X + n.W - l + 20;
            if (n.Y + n.H > vueY + h) vueY = n.Y + n.H - h + 20;
            if (n.X < vueX) vueX = n.X - 20;
            if (n.Y < vueY) vueY = n.Y - 20;
        }

        void FinirSaisie()
        {
            if (editee == null) return;
            Note n = editee; editee = null;
            pretSaisie = false; saisie.Visible = false;
            if (n.Texte.Trim().Length == 0) { tab.Notes.Remove(n); if (choisie == n) choisie = null; }
            Modifie();
        }

        void Supprimer(Note n)
        {
            FinirSaisie();
            if (!tab.Notes.Contains(n)) return;
            Memoriser(stock.EnTexte(tab));
            tab.Notes.Remove(n); choisie = null; Modifie();
        }

        void ChoisirOutil(bool dessin, bool efface)
        {
            FinirSaisie(); stylo = dessin; gomme = efface;
            bStylo.BackColor = dessin ? Encre : Color.White;
            bStylo.ForeColor = dessin ? Color.White : Encre;
            bGomme.BackColor = efface ? Encre : Color.White;
            bGomme.ForeColor = efface ? Color.White : Encre;
            toile.Cursor = dessin ? Cursors.Cross : efface ? Cursors.Hand : Cursors.Default;
            toile.Focus();
        }

        // La gomme enleve en entier chaque trait touche entre deux positions de la souris.
        void Gommer(PointF a, PointF b)
        {
            float rayon = 10 / zoom, pas = Math.Max(1f, rayon / 2);
            float l = Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
            int n = (int)(l / pas) + 1;
            int enleves = tab.Traits.RemoveAll(t => {
                for (int i = 0; i <= n; i++)
                    if (Touche(t, a.X + (b.X - a.X) * i / n, a.Y + (b.Y - a.Y) * i / n, rayon)) return true;
                return false;
            });
            if (enleves == 0) return;
            if (!bouge) { Memoriser(avant); bouge = true; }
            Modifie();
        }

        static bool Touche(Trait t, float x, float y, float rayon)
        {
            for (int i = 0; i + 3 < t.Points.Count; i += 2)
            {
                float x1 = t.Points[i], y1 = t.Points[i + 1], vx = t.Points[i + 2] - x1, vy = t.Points[i + 3] - y1;
                float d2 = vx * vx + vy * vy;
                float k = d2 == 0 ? 0 : Math.Max(0f, Math.Min(1f, ((x - x1) * vx + (y - y1) * vy) / d2));
                float ex = x - (x1 + k * vx), ey = y - (y1 + k * vy);
                if (ex * ex + ey * ey <= rayon * rayon) return true;
            }
            return false;
        }

        void ChoisirCouleur(int c)
        {
            couleur = c;
            for (int i = 0; i < bCouleurs.Count; i++)
            {
                bCouleurs[i].FlatAppearance.BorderSize = i == c ? P(3) : 1;
                bCouleurs[i].FlatAppearance.BorderColor = i == c ? Encre : Color.FromArgb(205, 207, 212);
            }
            if (choisie != null && choisie.Couleur != c)
            {
                Memoriser(stock.EnTexte(tab));
                choisie.Couleur = c; saisie.BackColor = Fonds[c]; Modifie();
            }
            if (editee != null) saisie.Focus();
        }

        // Tri date : les plus recentes d'abord ; un second clic inverse l'ordre.
        // Tri couleur : une ligne par couleur, les plus recentes d'abord dans chacune.
        void Trier(bool parCouleur)
        {
            ChoisirOutil(false, false);
            if (tab.Notes.Count < 2) return;
            Memoriser(stock.EnTexte(tab));
            if (!parCouleur) anciennesDabord = !anciennesDabord;
            int sens = !parCouleur && anciennesDabord ? 1 : -1;
            var rang = new Dictionary<Note, int>();
            float x0 = float.MaxValue, y0 = float.MaxValue;
            foreach (Note n in tab.Notes)
            {
                rang[n] = rang.Count;
                x0 = Math.Min(x0, n.X); y0 = Math.Min(y0, n.Y);
            }
            var ordre = new List<Note>(tab.Notes);
            ordre.Sort((a, b) => {
                int c = parCouleur ? NumeroCouleur(a).CompareTo(NumeroCouleur(b)) : 0;
                if (c != 0) return c;
                c = string.CompareOrdinal(a.Date, b.Date);
                return sens * (c != 0 ? c : rang[a].CompareTo(rang[b]));
            });
            const float ecart = 20;
            float largeur = Math.Max(LargeurNote, toile.Width / ecran - 80), x = x0, y = y0, haut = 0;
            Note avantElle = null;
            foreach (Note n in ordre)
            {
                bool autreCouleur = parCouleur && avantElle != null && NumeroCouleur(n) != NumeroCouleur(avantElle);
                avantElle = n;
                if (x > x0 && (autreCouleur || x + n.W > x0 + largeur)) { x = x0; y += haut + ecart; haut = 0; }
                n.X = x; n.Y = y; x += n.W + ecart; haut = Math.Max(haut, n.H);
            }
            // La liste garde l'ordre chronologique, pour departager les notes de meme date.
            ordre.Sort((a, b) => {
                int c = string.CompareOrdinal(a.Date, b.Date);
                return c != 0 ? c : rang[a].CompareTo(rang[b]);
            });
            tab.Notes = ordre;
            choisie = null; Modifie(); ToutVoir();
        }

        static int NumeroCouleur(Note n) { return Math.Abs(n.Couleur) % Fonds.Length; }

        void ToutVoir()
        {
            FinirSaisie();
            float x1 = float.MaxValue, y1 = float.MaxValue, x2 = float.MinValue, y2 = float.MinValue;
            Action<float, float> voir = (x, y) => { x1 = Math.Min(x1, x); y1 = Math.Min(y1, y); x2 = Math.Max(x2, x); y2 = Math.Max(y2, y); };
            foreach (Note n in tab.Notes) { voir(n.X, n.Y); voir(n.X + n.W, n.Y + n.H); }
            foreach (Trait t in tab.Traits) for (int i = 0; i + 1 < t.Points.Count; i += 2) voir(t.Points[i], t.Points[i + 1]);
            if (x1 > x2) { zoom = 1; vueX = vueY = -40; }
            else
            {
                float l = x2 - x1 + 80, h = y2 - y1 + 80;
                zoom = Math.Max(0.2f, Math.Min(1f, Math.Min(toile.Width / ecran / l, toile.Height / ecran / h)));
                vueX = x1 - 40; vueY = y1 - 40;
            }
            toile.Invalidate(); toile.Focus();
        }

        // ----- Souris -----
        void Appui(object o, MouseEventArgs e)
        {
            FinirSaisie(); toile.Focus();
            depart = e.Location; bouge = false;
            PointF p = VersTableau(e.Location);
            if (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Right) { geste = "vue"; return; }
            if (e.Button != MouseButtons.Left) return;
            if (stylo) { geste = "trait"; enCours = new Trait { Points = new List<float> { p.X, p.Y } }; return; }
            if (gomme) { geste = "gomme"; avant = stock.EnTexte(tab); choisie = null; Gommer(p, p); return; }
            Note n = NoteSous(p);
            choisie = n;
            if (n == null) { geste = "vue"; toile.Invalidate(); return; }
            if (ZoneCroix(n).Contains(e.Location)) { Supprimer(n); return; }
            avant = stock.EnTexte(tab);
            tab.Notes.Remove(n); tab.Notes.Add(n); // passe devant
            bool coin = p.X > n.X + n.W - 18 && p.Y > n.Y + n.H - 18;
            geste = coin ? "taille" : "note";
            dx = coin ? n.X + n.W - p.X : p.X - n.X;
            dy = coin ? n.Y + n.H - p.Y : p.Y - n.Y;
            toile.Invalidate();
        }

        void Deplace(object o, MouseEventArgs e)
        {
            if (geste == null) return;
            if (geste == "gomme") { Gommer(VersTableau(depart), VersTableau(e.Location)); depart = e.Location; return; }
            if (!bouge && geste != "trait" && Math.Abs(e.X - depart.X) + Math.Abs(e.Y - depart.Y) < P(4)) return;
            PointF p = VersTableau(e.Location);
            if (geste == "vue")
            {
                vueX -= (e.X - depart.X) / Ech; vueY -= (e.Y - depart.Y) / Ech; depart = e.Location;
            }
            else if (geste == "trait") { enCours.Points.Add(p.X); enCours.Points.Add(p.Y); }
            else
            {
                if (!bouge) Memoriser(avant);
                if (geste == "note") { choisie.X = p.X - dx; choisie.Y = p.Y - dy; }
                else
                {
                    choisie.W = Math.Max(120, p.X + dx - choisie.X);
                    choisie.H = Math.Max(70, p.Y + dy - choisie.Y);
                    Ajuster(choisie);
                }
                Modifie();
            }
            bouge = true; toile.Invalidate();
        }

        void Relache(object o, MouseEventArgs e)
        {
            if (geste == "trait" && enCours != null && enCours.Points.Count >= 4)
            {
                Memoriser(stock.EnTexte(tab));
                tab.Traits.Add(enCours); Modifie();
            }
            enCours = null; geste = null; toile.Invalidate();
        }

        void DoubleClic(object o, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || stylo || gomme) return;
            geste = null;
            PointF p = VersTableau(e.Location);
            Note n = NoteSous(p);
            if (n != null) { if (!ZoneCroix(n).Contains(e.Location)) Editer(n, true); return; }
            Memoriser(stock.EnTexte(tab));
            Editer(Creer(p.X, p.Y, ""), false);
        }

        void Molette(object o, MouseEventArgs e)
        {
            FinirSaisie();
            PointF p = VersTableau(e.Location);
            zoom = Math.Max(0.2f, Math.Min(3f, zoom * (e.Delta > 0 ? 1.12f : 1 / 1.12f)));
            vueX = p.X - e.X / Ech; vueY = p.Y - e.Y / Ech;
            toile.Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (editee != null)
            {
                if (k == Keys.Escape) { FinirSaisie(); toile.Focus(); return true; }
                if (k == (Keys.Control | Keys.A)) { saisie.SelectAll(); return true; }
                return base.ProcessCmdKey(ref m, k);
            }
            if (k == (Keys.Control | Keys.Z)) { Annuler(); return true; }
            if (k == (Keys.Control | Keys.N)) { NouvelleAuCentre(); return true; }
            if (k == Keys.Escape) { ChoisirOutil(false, false); return true; }
            if (k == Keys.Delete && choisie != null) { Supprimer(choisie); return true; }
            return base.ProcessCmdKey(ref m, k);
        }

        // ----- Enregistrement automatique et textes deposes -----
        void Entretien()
        {
            if (geste != null) return;
            try
            {
                string jour;
                List<string> recus = stock.PrendreDictee(out jour);
                if (recus.Count > 0)
                {
                    string sans = stock.EnTexte(tab);
                    var ajoutees = new List<Note>();
                    foreach (string s in recus) { PointF p = PlaceLibre(); Note n = Creer(p.X, p.Y, s); n.Date = jour; ajoutees.Add(n); }
                    // Si l'enregistrement rate, on retire ces notes : elles seront relues au tour suivant.
                    try { stock.Enregistrer(tab); }
                    catch (Exception) { foreach (Note n in ajoutees) tab.Notes.Remove(n); throw; }
                    Memoriser(sans); toile.Invalidate();
                    modifie = false; etat.Text = "Enregistré";
                }
                stock.DicteeEnregistree();
            }
            catch (IOException) { }                 // fichier occupe : on reessaie au tour suivant
            catch (UnauthorizedAccessException) { }
            if (modifie && (DateTime.UtcNow - derniereModif).TotalMilliseconds > 500) Sauver();
        }

        bool Sauver()
        {
            try { stock.Enregistrer(tab); modifie = false; etat.Text = "Enregistré"; return true; }
            catch (Exception) { etat.Text = "Pas enregistré, nouvel essai..."; return false; }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            FinirSaisie();
            if (modifie && !Sauver() && e.CloseReason == CloseReason.UserClosing)
                e.Cancel = MessageBox.Show(this, "Impossible d'enregistrer dans :\n" + stock.Dossier + "\n\nFermer quand même et perdre les derniers changements ?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes;
            base.OnFormClosing(e);
        }
    }

    static class Programme
    {
        [STAThread]
        static void Main(string[] args)
        {
            Natif.Nettete();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool premier;
            using (new Mutex(true, "BlocNotesTdah89", out premier))
            {
                if (!premier) { MessageBox.Show("Le Bloc-notes TDAH 89 est déjà ouvert.", "Bloc-notes TDAH 89"); return; }
                try
                {
                    string dossier = args.Length > 0 ? args[0]
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Bloc-notes TDAH 89");
                    var stock = new Stockage(dossier);
                    string avertissement;
                    Tableau t = stock.Charger(out avertissement);
                    if (avertissement != null) MessageBox.Show(avertissement, "Bloc-notes TDAH 89");
                    Application.Run(new Fenetre(stock, t));
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Le programme ne peut pas ouvrir tes notes.\n\n" + ex.Message, "Bloc-notes TDAH 89");
                }
            }
        }
    }
}
