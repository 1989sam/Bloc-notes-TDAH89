// Bloc-notes TDAH 89 : un tableau blanc tout simple pour Windows.
// La mise à jour est dans MiseAJour.cs. Compilation : voir compiler.bat
using System;
using System.Collections.Generic;
using System.Diagnostics;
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
[assembly: AssemblyVersion("1.11.0.0")]
[assembly: AssemblyFileVersion("1.11.0.0")]
[assembly: AssemblyCompany("INFANTINO")]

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
        public List<Trait> Traits { get; set; }   // dessin de la note, mesure depuis son coin en haut a gauche
        public Note() { Traits = new List<Trait>(); }
    }

    public class Trait
    {
        public List<float> Points { get; set; }
    }

    public class Tableau
    {
        public List<Note> Notes { get; set; }
        public List<Trait> Traits { get; set; }    // dessins libres faits avant la version 1.11
        public List<string> Noms { get; set; }     // nom de chaque couleur : Ecole, Maison...
        public Tableau() { Notes = new List<Note>(); Traits = new List<Trait>(); Noms = new List<string>(); }
    }

    // Demande deposee par le connecteur Claude dans un fichier demande-*.json.
    public class Demande
    {
        public string Action { get; set; }   // "ajouter", "couleur" ou "supprimer"
        public string Texte { get; set; }
        public int Couleur { get; set; }
        public string Date;                  // jour du depot, rempli a la lecture
    }

    // Place de la fenetre sur l'ecran.
    public class Place
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
        public bool Agrandie { get; set; }
        public bool Epinglee { get; set; }
    }

    // ----- Lecture et ecriture sur le disque -----
    public class Stockage
    {
        public readonly string Dossier, Fichier, Copie, Dictee, FichierPlace;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public Stockage(string dossier)
        {
            Dossier = dossier;
            Fichier = Path.Combine(dossier, "tableau.json");
            Copie = Path.Combine(dossier, "tableau-precedent.json");
            Dictee = Path.Combine(dossier, "a-ajouter.txt");
            FichierPlace = Path.Combine(dossier, "fenetre.json");
            Directory.CreateDirectory(dossier);
        }

        // Perdre la place de la fenetre n'est pas grave : une erreur ici ne bloque rien.
        public Place ChargerPlace()
        {
            try { return File.Exists(FichierPlace) ? json.Deserialize<Place>(File.ReadAllText(FichierPlace, Encoding.UTF8)) : null; }
            catch (Exception) { return null; }
        }

        public void EnregistrerPlace(Place p)
        {
            try { File.WriteAllText(FichierPlace, json.Serialize(p), new UTF8Encoding(false)); }
            catch (Exception) { }
        }

        public string EnTexte(Tableau t) { return json.Serialize(t); }

        public Tableau DepuisTexte(string s)
        {
            Tableau t = json.Deserialize<Tableau>(s);
            if (t == null) throw new InvalidDataException("Fichier vide");
            if (t.Notes == null) t.Notes = new List<Note>();
            if (t.Traits == null) t.Traits = new List<Trait>();
            if (t.Noms == null) t.Noms = new List<string>();
            t.Notes.RemoveAll(n => n == null);
            t.Traits.RemoveAll(Illisible);
            foreach (Note n in t.Notes)
            {
                if (n.Texte == null) n.Texte = "";
                if (n.Traits == null) n.Traits = new List<Trait>();
                n.Traits.RemoveAll(Illisible);
            }
            return t;
        }

        static bool Illisible(Trait r) { return r == null || r.Points == null || r.Points.Count < 4; }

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

        // Le connecteur ecrit chaque demande sous un autre nom puis la renomme : elle est donc toujours complete.
        public List<Demande> LireDemandes(List<string> fichiers)
        {
            var res = new List<Demande>();
            string[] trouves = Directory.GetFiles(Dossier, "demande-*.json");
            Array.Sort(trouves, StringComparer.Ordinal);
            foreach (string f in trouves)
            {
                string contenu = File.ReadAllText(f, Encoding.UTF8);
                try
                {
                    string jour = Jour(File.GetLastWriteTime(f));
                    foreach (Demande d in json.Deserialize<List<Demande>>(contenu))
                        if (d != null && !string.IsNullOrEmpty(d.Texte)) { d.Date = jour; res.Add(d); }
                    fichiers.Add(f);
                }
                catch (Exception)
                {
                    string cote = f + ".illisible"; // mis de cote, pour ne pas le relire sans fin
                    if (File.Exists(cote)) File.Delete(cote);
                    File.Move(f, cote);
                }
            }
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
            Color.FromArgb(172, 224, 178), Color.FromArgb(168, 212, 250),
            Color.FromArgb(255, 188, 112), Color.FromArgb(214, 192, 250) };
        static readonly string[] NomsCouleurs = { "Jaune", "Rose", "Vert", "Bleu", "Orange", "Violet" };
        static readonly Color Encre = Color.FromArgb(28, 30, 36);
        const float LargeurNote = 220, HauteurNote = 110, Marge = 12, Croix = 24, Bord = 4;

        readonly Stockage stock;
        Tableau tab;
        readonly Toile toile = new Toile();
        readonly TextBox saisie = new TextBox();
        const string Nom = "Bloc-notes TDAH 89";
        readonly Button bStylo = new Button(), bGomme = new Button(), bEpingler = new Button(), bAnnuler = new Button(), bMaj = new Button();
        Nouveaute majDisponible;
        bool majEnCours;
        readonly List<Button> bCouleurs = new List<Button>();
        readonly ToolTip bulle = new ToolTip();
        readonly System.Windows.Forms.Timer minuteur = new System.Windows.Forms.Timer();
        readonly List<string> historique = new List<string>();
        readonly float ecran;      // agrandissement de l'affichage Windows

        float zoom = 1, vueX = -40, vueY = -40;
        int couleur = 0;
        bool stylo, gomme, modifie, pretSaisie, anciennesDabord = true, epinglee, agrandieFixe;
        Rectangle placeFixe;
        DateTime derniereModif;
        Note choisie, editee;
        Note feuille;              // note dans laquelle on est en train de dessiner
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
            Etat("Enregistré");
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(P(1180), P(700));
            MinimumSize = new Size(P(320), P(260));
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            var barre = new FlowLayoutPanel {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.White, Padding = new Padding(P(8), P(6), P(8), P(6)) };
            barre.Controls.Add(Bouton(new Button(), "Nouvelle note", 108, (o, e) => NouvelleAuCentre()));
            Button dicter = Bouton(new Button(), "Dicter", 80, (o, e) => Dicter());
            dicter.BackColor = Encre; dicter.ForeColor = Color.White;
            barre.Controls.Add(dicter);
            barre.Controls.Add(Bouton(bStylo, "Dessiner", 76, (o, e) => BasculerStylo()));
            barre.Controls.Add(Bouton(bGomme, "Gomme", 70, (o, e) => ChoisirOutil(false, !gomme)));
            for (int i = 0; i < Fonds.Length; i++)
            {
                int c = i;
                Button b = Bouton(new Button(), "", 32, (o, e) => ChoisirCouleur(c));
                b.BackColor = Fonds[i];
                b.MouseUp += (o, e) => { if (e.Button == MouseButtons.Right) NommerCouleurs(c); };
                bCouleurs.Add(b); barre.Controls.Add(b);
            }
            barre.Controls.Add(Bouton(new Button(), "Noms", 64, (o, e) => NommerCouleurs(couleur)));
            MajNoms();
            barre.Controls.Add(Bouton(bAnnuler, "Annuler", 70, (o, e) => Annuler()));
            barre.Controls.Add(Bouton(new Button(), "Tri date", 78, (o, e) => Trier(false)));
            barre.Controls.Add(Bouton(new Button(), "Tri couleur", 88, (o, e) => Trier(true)));
            barre.Controls.Add(Bouton(new Button(), "Tout voir", 74, (o, e) => ToutVoir()));
            barre.Controls.Add(Bouton(bEpingler, "Épingler", 76, (o, e) => Epingler(!epinglee)));
            barre.Controls.Add(Bouton(bMaj, "Mise à jour", 92, (o, e) => { if (majDisponible != null) InstallerMaj(); else VerifierMaj(true); }));
            bulle.SetToolTip(bMaj, "Vérifie sur GitHub si une version plus récente existe");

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
            ReprendrePlace(stock.ChargerPlace());
            Shown += (o, e) => { if (tab.Notes.Count + tab.Traits.Count > 0) ToutVoir(); toile.Focus(); VerifierMaj(false); };
        }

        void Etat(string s) { Text = Nom + " " + MiseAJour.Actuelle.ToString(2) + " - " + s; }

        // ----- Mise à jour -----
        void Sur(MethodInvoker action)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(action); }
            catch (InvalidOperationException) { } // fenêtre fermée entre-temps
        }

        static void Fond(ThreadStart action) { var t = new Thread(action); t.IsBackground = true; t.Start(); }

        // Au démarrage la vérification est muette ; après un clic, elle dit toujours ce qu'elle a trouvé.
        void VerifierMaj(bool clic)
        {
            if (majEnCours) return;
            majEnCours = true;
            if (clic) bMaj.Text = "Patiente...";
            Fond(() =>
            {
                if (!clic) { Thread.Sleep(3000); MiseAJour.Nettoyer(Application.ExecutablePath); }
                Nouveaute n = null; string erreur = null;
                try { n = MiseAJour.Chercher(); }
                catch (System.Net.WebException) { erreur = "GitHub ne répond pas. Vérifie la connexion Internet, ou le filtrage de l'école."; }
                catch (Exception ex) { erreur = ex.Message; }
                Sur(() =>
                {
                    majEnCours = false;
                    bMaj.Text = "Mise à jour";
                    if (erreur != null) { if (clic) MessageBox.Show(this, erreur, Nom, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    if (n.Version > MiseAJour.Actuelle)
                    {
                        majDisponible = n;
                        bMaj.Text = "Installer la " + n.Version.ToString(2); bMaj.Width = P(110);
                        bMaj.BackColor = Color.FromArgb(200, 30, 40); bMaj.ForeColor = Color.White;
                        if (clic) InstallerMaj();
                        return;
                    }
                    bMaj.Text = "À jour"; bMaj.ForeColor = Color.FromArgb(20, 120, 60);
                    if (clic) MessageBox.Show(this, "Tu as la dernière version (" + MiseAJour.Actuelle.ToString(2) + ").", Nom, MessageBoxButtons.OK, MessageBoxIcon.Information);
                });
            });
        }

        void InstallerMaj()
        {
            if (majEnCours) return;
            if (MessageBox.Show(this, "La version " + majDisponible.Version.ToString(2) + " est disponible (ici : " + MiseAJour.Actuelle.ToString(2) + ").\n\nNouveautés : " + majDisponible.Texte +
                "\n\nL'installer maintenant ? Le programme va redémarrer. Les notes sont gardées.", Nom, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            majEnCours = true;
            string programme = Application.ExecutablePath;
            Fond(() =>
            {
                Exception erreur = null;
                try { MiseAJour.Installer(majDisponible, programme, p => Sur(() => { if (majEnCours) bMaj.Text = p + " %"; })); }
                catch (Exception ex) { erreur = ex; }
                Sur(() =>
                {
                    majEnCours = false;
                    if (erreur == null)
                    {
                        Programme.Relancer = programme; // relancé par Main, une fois les notes enregistrées et la fenêtre fermée
                        Close();
                        if (!IsDisposed) { Programme.Relancer = null; bMaj.Text = "Au prochain"; bMaj.Enabled = false; }
                        return;
                    }
                    bMaj.Text = "Installer la " + majDisponible.Version.ToString(2);
                    string t = erreur is UnauthorizedAccessException ? "Pas le droit d'écrire dans ce dossier. Place le programme dans un autre dossier." : erreur.Message;
                    if (MessageBox.Show(this, t + "\n\nOuvrir la page GitHub pour la télécharger à la main ?", Nom, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                        try { Process.Start(MiseAJour.Page); } catch (Exception) { }
                });
            });
        }

        // ----- Place de la fenetre -----
        static bool ALEcran(Rectangle r)
        {
            // La barre de titre doit rester attrapable sur un des ecrans.
            var titre = new Rectangle(r.X, r.Y, r.Width, 30);
            foreach (Screen e in Screen.AllScreens)
            {
                Rectangle v = Rectangle.Intersect(e.WorkingArea, titre);
                if (v.Width >= 100 && v.Height >= 15) return true;
            }
            return false;
        }

        void ReprendrePlace(Place p)
        {
            if (p == null) return;
            var r = new Rectangle(p.X, p.Y, p.W, p.H);
            if (r.Width < 100 || r.Height < 100 || !ALEcran(r)) return; // ecran debranche : on repart au centre
            StartPosition = FormStartPosition.Manual;
            Bounds = r;
            if (p.Agrandie) WindowState = FormWindowState.Maximized;
            if (p.Epinglee) Shown += (o, e) => Epingler(true);
        }

        void GarderPlace()
        {
            Rectangle r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            if (epinglee && !agrandieFixe) r = placeFixe;
            stock.EnregistrerPlace(new Place { X = r.X, Y = r.Y, W = r.Width, H = r.Height,
                Agrandie = epinglee ? agrandieFixe : WindowState == FormWindowState.Maximized, Epinglee = epinglee });
        }

        void Epingler(bool oui)
        {
            agrandieFixe = oui && WindowState == FormWindowState.Maximized;
            placeFixe = Bounds;
            epinglee = oui;
            if (!agrandieFixe) MaximizeBox = !oui;
            bEpingler.BackColor = oui ? Encre : Color.White;
            bEpingler.ForeColor = oui ? Color.White : Encre;
            GarderPlace();
            if (editee != null) saisie.Focus(); else toile.Focus();
        }

        protected override void WndProc(ref Message m)
        {
            if (epinglee && m.Msg == 0x112) // WM_SYSCOMMAND
            {
                int c = (int)(m.WParam.ToInt64() & 0xFFF0);
                // Deplacer, redimensionner, agrandir ; reduire dans la barre des taches reste permis.
                if (c == 0xF010 || c == 0xF000 || (c == 0xF030 && !agrandieFixe) ||
                    (c == 0xF120 && WindowState == FormWindowState.Maximized)) return;
            }
            base.WndProc(ref m);
            if (epinglee && m.Msg == 0x84) // WM_NCHITTEST : pas de fleches de redimensionnement sur les bords
            {
                long z = m.Result.ToInt64();
                if (z >= 10 && z <= 17) m.Result = new IntPtr(18);
            }
        }

        // Windows + fleches et autres : on revient a la place choisie, si elle est toujours a l'ecran.
        void TenirPlace()
        {
            if (!epinglee || agrandieFixe || WindowState == FormWindowState.Minimized) return;
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            if (Bounds != placeFixe && ALEcran(placeFixe)) Bounds = placeFixe;
        }

        int P(float v) { return (int)Math.Round(v * ecran); }

        Button Bouton(Button b, string texte, int largeur, EventHandler clic)
        {
            b.Text = texte; b.Size = new Size(P(largeur), P(36));
            b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = Color.FromArgb(205, 207, 212);
            b.BackColor = Color.White; b.ForeColor = Encre;
            b.Margin = new Padding(P(2), P(3), P(2), P(3)); b.Click += clic;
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
            // Ni son dessin.
            foreach (Trait t in n.Traits)
                for (int i = 0; i + 1 < t.Points.Count; i += 2)
                {
                    n.W = Math.Max(n.W, t.Points[i] + Bord); n.H = Math.Max(n.H, t.Points[i + 1] + Bord);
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
            using (var p = new Pen(Color.FromArgb(196, 60, 40), Math.Max(1f, 3.5f * Ech)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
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
                    TextRenderer.DrawText(g, Entete(n), petite,
                        Rectangle.Round(new RectangleF(r.X + Marge * Ech, r.Y, r.Width - (Marge + Croix) * Ech, Croix * Ech)),
                        Color.FromArgb(72, 74, 82), TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.PreserveGraphicsClipping);
                    if (n != editee)
                        TextRenderer.DrawText(g, n.Texte, f, ZoneTexte(n), Encre,
                            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping);
                    foreach (Trait t in n.Traits) DessinerTrait(g, p, t, n.X, n.Y);
                    if (enCours != null && n == feuille) DessinerTrait(g, p, enCours, n.X, n.Y);
                }
                // Les anciens dessins libres restent au-dessus des notes.
                foreach (Trait t in tab.Traits) DessinerTrait(g, p, t, 0, 0);
            }
        }

        // Ligne discrete en haut de la note : la date, puis le nom de sa couleur.
        string Entete(Note n)
        {
            string d = DateLisible(n.Date), nom = NomDe(NumeroCouleur(n));
            return d == "" ? nom : nom == "" ? d : d + "  -  " + nom;
        }

        static string DateLisible(string jour)
        {
            DateTime d;
            return DateTime.TryParseExact(jour, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                ? d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "";
        }

        void DessinerTrait(Graphics g, Pen p, Trait t, float x0, float y0)
        {
            int n = t.Points.Count / 2;
            if (n < 2) return;
            var pts = new PointF[n];
            for (int i = 0; i < n; i++) pts[i] = new PointF((t.Points[2 * i] + x0 - vueX) * Ech, (t.Points[2 * i + 1] + y0 - vueY) * Ech);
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
            List<string> noms = tab.Noms; // Annuler ne touche pas aux noms des couleurs
            tab = stock.DepuisTexte(historique[historique.Count - 1]);
            tab.Noms = noms;
            historique.RemoveAt(historique.Count - 1);
            choisie = null; MajAnnuler(); Modifie(); toile.Focus();
        }

        void Modifie()
        {
            modifie = true; derniereModif = DateTime.UtcNow;
            Etat("Enregistrement...");
            toile.Invalidate();
        }

        Note Creer(float x, float y, string texte)
        {
            var n = new Note { X = x, Y = y, W = LargeurNote, H = HauteurNote, Texte = texte, Couleur = couleur, Date = Stockage.Jour(DateTime.Now) };
            Ajuster(n); tab.Notes.Add(n);
            return n;
        }

        // Premiere place libre dans la partie visible, puis en dessous.
        PointF PlaceLibre() { return PlaceLibre(LargeurNote, HauteurNote); }

        PointF PlaceLibre(float largeur, float hauteur)
        {
            float pas = 20, l = toile.Width / Ech;
            float x0 = vueX + pas, y0 = vueY + pas;
            int colonnes = Math.Max(1, (int)((l - pas) / (LargeurNote + pas)));
            for (int i = 0; i < 4000; i++)
            {
                float x = x0 + (i % colonnes) * (LargeurNote + pas), y = y0 + (i / colonnes) * (HauteurNote + pas);
                var r = new RectangleF(x, y, largeur, hauteur);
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
            if (Vide(n)) { tab.Notes.Remove(n); if (choisie == n) choisie = null; }
            Modifie();
        }

        static bool Vide(Note n) { return n.Texte.Trim().Length == 0 && n.Traits.Count == 0; }

        void Supprimer(Note n)
        {
            FinirSaisie();
            if (!tab.Notes.Contains(n)) return;
            Memoriser(stock.EnTexte(tab));
            tab.Notes.Remove(n); choisie = null; Modifie();
        }

        // Dessiner se fait dans la note ouverte ou selectionnee. Sans note, on en cree une grande.
        void BasculerStylo()
        {
            if (stylo) { ChoisirOutil(false, false); return; }
            Note n = editee ?? choisie;
            FinirSaisie();
            if (n == null)
            {
                Memoriser(stock.EnTexte(tab));
                PointF p = PlaceLibre(320, 240);
                n = Creer(p.X, p.Y, "");
                n.W = 320; n.H = 240;
            }
            else if (!tab.Notes.Contains(n)) tab.Notes.Add(n); // note encore vide, que FinirSaisie vient de retirer
            choisie = n;
            RendreVisible(n);
            ChoisirOutil(true, false);
            Modifie();
        }

        void ChoisirOutil(bool dessin, bool efface)
        {
            FinirSaisie();
            // Une note restee sans texte ni dessin disparait quand on pose l'outil.
            if (!dessin && tab.Notes.RemoveAll(Vide) > 0)
            {
                if (choisie != null && !tab.Notes.Contains(choisie)) choisie = null;
                Modifie();
            }
            stylo = dessin; gomme = efface;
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
            int enleves = 0;
            for (int i = 0; i <= n; i++)
            {
                float x = a.X + (b.X - a.X) * i / n, y = a.Y + (b.Y - a.Y) * i / n;
                enleves += tab.Traits.RemoveAll(t => Touche(t, x, y, rayon));
                // Seulement la note du dessus : pas le dessin d'une note cachee dessous.
                Note sous = NoteSous(new PointF(x, y));
                if (sous != null) enleves += sous.Traits.RemoveAll(t => Touche(t, x - sous.X, y - sous.Y, rayon));
            }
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

        string NomDe(int c) { return c < tab.Noms.Count && tab.Noms[c] != null ? tab.Noms[c] : ""; }

        void MajNoms()
        {
            for (int i = 0; i < bCouleurs.Count; i++)
            {
                string n = NomDe(i);
                bCouleurs[i].AccessibleName = n == "" ? NomsCouleurs[i] : NomsCouleurs[i] + " : " + n;
                bulle.SetToolTip(bCouleurs[i], bCouleurs[i].AccessibleName);
            }
        }

        // Petite fenetre avec un nom par couleur.
        void NommerCouleurs(int premiere)
        {
            FinirSaisie();
            using (var f = new Form())
            {
                f.Text = "Nom des couleurs"; f.AutoScaleMode = AutoScaleMode.None; f.Font = Font;
                f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = f.MinimizeBox = f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent; f.BackColor = Color.White;
                f.ClientSize = new Size(P(320), P(20 + 42 * Fonds.Length + 56));
                var champs = new List<TextBox>();
                for (int i = 0; i < Fonds.Length; i++)
                {
                    var carre = new Panel { BackColor = Fonds[i], Bounds = new Rectangle(P(20), P(20 + 42 * i), P(30), P(30)) };
                    var champ = new TextBox { Text = NomDe(i), MaxLength = 20, AccessibleName = NomsCouleurs[i],
                        Bounds = new Rectangle(P(62), P(22 + 42 * i), P(238), P(28)) };
                    champs.Add(champ); f.Controls.Add(champ); f.Controls.Add(carre);
                }
                Button ok = Bouton(new Button(), "Valider", 100, (o, e) => { });
                Button non = Bouton(new Button(), "Fermer", 100, (o, e) => { });
                ok.DialogResult = DialogResult.OK; non.DialogResult = DialogResult.Cancel;
                ok.BackColor = Encre; ok.ForeColor = Color.White;
                int bas = P(20 + 42 * Fonds.Length + 4);
                ok.Location = new Point(P(200), bas); non.Location = new Point(P(92), bas);
                f.Controls.Add(ok); f.Controls.Add(non);
                f.AcceptButton = ok; f.CancelButton = non;
                f.Shown += (o, e) => { champs[premiere].Focus(); champs[premiere].SelectAll(); };
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    var noms = new List<string>();
                    foreach (TextBox c in champs) noms.Add(c.Text.Trim());
                    tab.Noms = noms; MajNoms(); Modifie();
                }
            }
            toile.Focus();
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
            if (stylo)
            {
                feuille = NoteSous(p);
                if (feuille == null) { bulle.Show("Dessine à l'intérieur d'une note.", toile, e.X + P(14), e.Y + P(14), 1800); return; }
                avant = stock.EnTexte(tab);
                tab.Notes.Remove(feuille); tab.Notes.Add(feuille); // passe devant
                choisie = feuille;
                geste = "trait"; enCours = new Trait { Points = new List<float>() };
                AjouterPoint(p); toile.Invalidate();
                return;
            }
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

        // Le trait s'arrete au bord de sa note.
        void AjouterPoint(PointF p)
        {
            enCours.Points.Add(Math.Max(Bord, Math.Min(feuille.W - Bord, p.X - feuille.X)));
            enCours.Points.Add(Math.Max(Bord, Math.Min(feuille.H - Bord, p.Y - feuille.Y)));
        }

        void Deplace(object o, MouseEventArgs e)
        {
            if (stylo && geste == null) toile.Cursor = NoteSous(VersTableau(e.Location)) != null ? Cursors.Cross : Cursors.No;
            if (geste == null) return;
            if (geste == "gomme") { Gommer(VersTableau(depart), VersTableau(e.Location)); depart = e.Location; return; }
            if (!bouge && geste != "trait" && Math.Abs(e.X - depart.X) + Math.Abs(e.Y - depart.Y) < P(4)) return;
            PointF p = VersTableau(e.Location);
            if (geste == "vue")
            {
                vueX -= (e.X - depart.X) / Ech; vueY -= (e.Y - depart.Y) / Ech; depart = e.Location;
            }
            else if (geste == "trait") AjouterPoint(p);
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
            if (geste == "trait" && enCours != null && enCours.Points.Count >= 4 && tab.Notes.Contains(feuille))
            {
                Memoriser(avant);
                feuille.Traits.Add(enCours); Modifie();
            }
            enCours = null; feuille = null; geste = null; toile.Invalidate();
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
            TenirPlace();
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
                    modifie = false; Etat("Enregistré");
                }
                stock.DicteeEnregistree();
                Demandes();
            }
            catch (IOException) { }                 // fichier occupe : on reessaie au tour suivant
            catch (UnauthorizedAccessException) { }
            if (modifie && (DateTime.UtcNow - derniereModif).TotalMilliseconds > 500) Sauver();
        }

        static bool MemeTexte(string a, string b)
        {
            return a.Replace("\r", "").Trim() == b.Replace("\r", "").Trim();
        }

        // Ajouts en couleur, changements de couleur et suppressions demandes par le connecteur.
        void Demandes()
        {
            var fichiers = new List<string>();
            List<Demande> recues = stock.LireDemandes(fichiers);
            if (fichiers.Count == 0) return;
            string sans = stock.EnTexte(tab);
            var listeAvant = new List<Note>(tab.Notes);
            bool retiree = false;
            var ajoutees = new List<Note>();
            var changees = new List<Note>();
            var avantelles = new List<int>();
            foreach (Demande d in recues)
            {
                int c = Math.Abs(d.Couleur) % Fonds.Length;
                if (d.Action == "ajouter")
                {
                    PointF p = PlaceLibre();
                    Note n = Creer(p.X, p.Y, d.Texte);
                    n.Couleur = c; n.Date = d.Date; ajoutees.Add(n);
                }
                else if (d.Action == "supprimer")
                {
                    // Une note ouverte en ecriture n'est jamais retiree sous les doigts de la personne.
                    if (tab.Notes.RemoveAll(n => n != editee && MemeTexte(n.Texte, d.Texte)) > 0) retiree = true;
                }
                else if (d.Action == "couleur")
                    foreach (Note n in tab.Notes)
                        if (n.Couleur != c && MemeTexte(n.Texte, d.Texte))
                        {
                            changees.Add(n); avantelles.Add(n.Couleur); n.Couleur = c;
                        }
            }
            if (retiree || ajoutees.Count + changees.Count > 0)
            {
                // Si l'enregistrement rate, on defait tout : les demandes seront relues au tour suivant.
                try { stock.Enregistrer(tab); }
                catch (Exception)
                {
                    tab.Notes = listeAvant;
                    for (int i = changees.Count - 1; i >= 0; i--) changees[i].Couleur = avantelles[i];
                    throw;
                }
                Memoriser(sans);
                if (choisie != null && !tab.Notes.Contains(choisie)) choisie = null;
                if (editee != null) saisie.BackColor = Fonds[NumeroCouleur(editee)];
                toile.Invalidate();
            }
            foreach (string f in fichiers) File.Delete(f);
        }

        bool Sauver()
        {
            try { stock.Enregistrer(tab); modifie = false; Etat("Enregistré"); return true; }
            catch (Exception) { Etat("Pas enregistré, nouvel essai..."); return false; }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            ChoisirOutil(false, false);
            if (modifie && !Sauver() && e.CloseReason == CloseReason.UserClosing)
                e.Cancel = MessageBox.Show(this, "Impossible d'enregistrer dans :\n" + stock.Dossier + "\n\nFermer quand même et perdre les derniers changements ?",
                    Nom, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes;
            if (!e.Cancel) GarderPlace();
            base.OnFormClosing(e);
        }
    }

    static class Programme
    {
        public static string Relancer; // programme à rouvrir après une mise à jour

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
            if (Relancer != null)
                try { Process.Start(Relancer, args.Length > 0 ? "\"" + args[0] + "\"" : ""); } catch (Exception) { }
        }
    }
}
