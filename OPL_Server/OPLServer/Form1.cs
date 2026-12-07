using SMBLibrary;
using SMBLibrary.Authentication.GSSAPI;
using SMBLibrary.Authentication.NTLM;
using SMBLibrary.Server;
using SMBLibrary.Win32;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Windows.Forms;
using Utilities;

namespace OPLServer
{
    public partial class Form1 : Form
    {
        #region SMBServer variables

        private SMBServer m_server;
        private IPAddress serverAddress = IPAddress.Any;
        private SMBTransportType transportType = SMBTransportType.DirectTCPTransport;
        private NTLMAuthenticationProviderBase authenticationMechanism;
        private UserCollection users = new UserCollection();
        private LogWriter m_logWriter;
        
        #endregion
        
        #region App variables

        private static string AppPath = AppDomain.CurrentDomain.BaseDirectory;
        public delegate void addLog(string a, string b, string c, string d);

        private bool allowshowdisplay = true;
        private bool isServerRunning = false;
        private bool startOnLoad = false;
        private const int MaxLogItems = 1000;
        private Panel pnlConsoleHeader;
        private Panel pnlNavTabs;
        private Panel pnlContentHost;
        private Panel pnlTabLogs;
        private Panel pnlTabNetwork;
        private Panel pnlTabGames;
        private Panel pnlTabAbout;
        private ModernTabButton tabLogs;
        private ModernTabButton tabNetwork;
        private ModernTabButton tabGames;
        private ModernTabButton tabAbout;
        private Label lblPs2Brand;
        private Label lblShareBanner;
        private ModernButton btnPower;
        private ModernButton btnTray;
        private ModernButton btnMinimize;
        private ModernButton btnClose;
        private ModernButton btnToggleLog;
        private ModernButton btnToggleAutoScroll;
        private ModernButton btnFilterInfo;
        private ModernButton btnFilterWarn;
        private ModernButton btnFilterError;
        private ModernButton btnFilterDebug;
        private ModernButton btnClearLog;
        private TextBox txtNetIp;
        private TextBox txtNetPort;
        private TextBox txtNetShareName;
        private TextBox txtNetSharePath;
        private ModernButton btnNetSave;
        private ModernButton btnNetBrowse;
        private ModernButton btnNetOpenFolder;
        private ListView lstvwGames;
        private Label lblGamesSummary;
        private bool isDraggingWindow = false;
        private Point dragStartPoint;
        public bool isLoadingSettings = false;
        public bool silentMode = false;
        public string sharePath = AppPath + "PS2";
        public string shareName = "PS2";
        public string serverIpSetting = "0.0.0.0";
        public int serverPort = 1024;
        public bool logEnabled = true;
        public bool autoScrollLog = false;
        public bool logLvlCritical = true;
        public bool logLvlDebug = false;
        public bool logLvlError = true;
        public bool logLvlInfo = true;
        public bool logLvlTrace = true;
        public bool logLvlVerbose = false;
        public bool logLvlWarn = true;
        
        #endregion

        #region Form Methods and GUI

        public Form1()
        {
            InitializeComponent();
            InitializePs2SlimChrome();

            loadSettings();

            if (!Directory.Exists(sharePath))
            {
                Directory.CreateDirectory(sharePath);
            }

            mainInit();
            ParseCommandLineArgs(Environment.GetCommandLineArgs());
            enableLog(logEnabled);
            SyncModernLogButtons();
        }

        private void ParseCommandLineArgs(string[] args)
        {
            foreach (string arg in args)
            {
                if (arg.StartsWith("/IP=", StringComparison.OrdinalIgnoreCase))
                {
                    string ipArg = arg.Substring(4).Trim();
                    IPAddress parsed;
                    if (IPAddress.TryParse(ipArg, out parsed))
                    {
                        serverIpSetting = parsed.ToString();
                        serverAddress = parsed;
                        UpdateStatusLabel();
                    }
                }
            }

            if (existArg("/NOLOG", args))
            {
                logEnabled = false;
                isLoadingSettings = true;
                tsbEnableLog.Checked = false;
                isLoadingSettings = false;
            }

            if (existArg("/SILENT", args))
            {
                silentMode = true;
            }

            if (existArg("/START", args))
            {
                startOnLoad = true;
            }

            if (existArg("/HIDE", args))
            {
                allowshowdisplay = false;
                tsbToTray_Click(null, null);
            }
        }

        private bool existArg(string arg, string[] args)
        {
            foreach (string strarg in args)
            {
                if (arg.ToUpper() == strarg.ToUpper()) return true;
            }

            return false;
        }

        protected override void SetVisibleCore(bool value)
        {
            base.SetVisibleCore(allowshowdisplay ? value : allowshowdisplay);
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            try
            {
                Ps2SlimGraphics.ApplyRoundedRegion(this, 14);
                Form1_Resize(sender, e);
            }
            catch (Exception ex)
            {
                addLogList(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "Warning", "UI", ex.Message);
            }

            if (startOnLoad && !isServerRunning)
            {
                SetServerRunning(true);
            }

            try
            {
                RefreshGamesList();
            }
            catch (Exception ex)
            {
                addLogList(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "Warning", "Games", ex.Message);
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (m_server != null)
            {
                m_server.Stop();
            }
            if (m_logWriter != null)
            {
                m_logWriter.CloseLogFile();
            }
        }

        private void Form1_Resize(object sender, EventArgs e)
        {
            Ps2SlimGraphics.ApplyRoundedRegion(this, 14);
            if (pnlConsoleHeader != null)
            {
                pnlConsoleHeader.Invalidate();
            }
            lstvwLog.Columns[0].Width = 140;
            lstvwLog.Columns[1].Width = 92;
            lstvwLog.Columns[2].Width = 90;
            int remaining = lstvwLog.ClientSize.Width - lstvwLog.Columns[0].Width - lstvwLog.Columns[1].Width - lstvwLog.Columns[2].Width - 6;
            lstvwLog.Columns[3].Width = Math.Max(180, remaining);

            if (lstvwGames != null && lstvwGames.Columns.Count >= 3)
            {
                lstvwGames.Columns[1].Width = 80;
                lstvwGames.Columns[2].Width = 100;
                lstvwGames.Columns[0].Width = Math.Max(220, lstvwGames.ClientSize.Width - 186);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle borderRect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = Ps2SlimGraphics.CreateRoundedRectPath(borderRect, 14))
            using (Pen pen = new Pen(Ps2SlimColors.ChassisBorder, 1.5f))
            {
                e.Graphics.DrawPath(pen, path);
            }
        }

        private void InitializePs2SlimChrome()
        {
            string exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                Icon appIcon = Icon.ExtractAssociatedIcon(exePath);
                if (appIcon != null)
                {
                    this.Icon = appIcon;
                    notifyIcon1.Icon = appIcon;
                }
            }

            this.FormBorderStyle = FormBorderStyle.None;
            this.BackColor = Ps2SlimColors.ChassisMatte;
            this.ForeColor = Ps2SlimColors.TextPrimary;
            this.DoubleBuffered = true;
            this.Padding = new Padding(10, 2, 10, 8);
            this.MinimumSize = new Size(820, 480);
            this.Size = new Size(1000, 540);

            pnlConsoleHeader = new Panel();
            pnlConsoleHeader.Dock = DockStyle.Top;
            pnlConsoleHeader.Height = 76;
            pnlConsoleHeader.BackColor = Ps2SlimColors.ChassisMatte;
            pnlConsoleHeader.Paint += delegate(object s, PaintEventArgs pe)
            {
                Ps2SlimGraphics.PaintConsoleHeader(pe.Graphics, pnlConsoleHeader.ClientRectangle, isServerRunning);
            };
            AttachDragHandlers(pnlConsoleHeader);

            lblPs2Brand = new Label();
            lblPs2Brand.AutoSize = true;
            lblPs2Brand.Location = new Point(88, 11);
            lblPs2Brand.Font = new Font("Segoe UI", 11.5f, FontStyle.Bold);
            lblPs2Brand.ForeColor = Ps2SlimColors.Ps2Cyan;
            lblPs2Brand.BackColor = Color.Transparent;
            lblPs2Brand.Text = "PS2 SLIM  |  OPL SERVER  v2.1";
            AttachDragHandlers(lblPs2Brand);

            lblShareBanner = new Label();
            lblShareBanner.AutoSize = false;
            lblShareBanner.Location = new Point(18, 46);
            lblShareBanner.Size = new Size(700, 18);
            lblShareBanner.Font = new Font("Consolas", 8.5f, FontStyle.Regular);
            lblShareBanner.ForeColor = Ps2SlimColors.TextMuted;
            lblShareBanner.BackColor = Ps2SlimColors.GlossyStrip;
            lblShareBanner.Text = "Share: \\\\0.0.0.0\\PS2";
            AttachDragHandlers(lblShareBanner);

            btnPower = CreateChromeButton("POWER ON", new Point(pnlConsoleHeader.Width - 250, 9), new Size(104, 26), Ps2SlimColors.PanelDark);
            btnPower.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnPower.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            btnPower.Click += delegate(object s, EventArgs ea)
            {
                SetServerRunning(!isServerRunning);
            };

            btnTray = CreateChromeButton("Tray", new Point(pnlConsoleHeader.Width - 140, 9), new Size(46, 26), Ps2SlimColors.PanelDark);
            btnTray.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnTray.Click += tsbToTray_Click;

            btnMinimize = CreateChromeButton("_", new Point(pnlConsoleHeader.Width - 90, 9), new Size(36, 26), Ps2SlimColors.PanelDark);
            btnMinimize.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnMinimize.Click += delegate(object s, EventArgs ea) { this.WindowState = FormWindowState.Minimized; };

            btnClose = CreateChromeButton("X", new Point(pnlConsoleHeader.Width - 50, 9), new Size(36, 26), Ps2SlimColors.PanelDark);
            btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnClose.HoverBackColor = Ps2SlimColors.CloseHover;
            btnClose.Click += delegate(object s, EventArgs ea) { this.Close(); };

            pnlConsoleHeader.Controls.Add(lblPs2Brand);
            pnlConsoleHeader.Controls.Add(lblShareBanner);
            pnlConsoleHeader.Controls.Add(btnPower);
            pnlConsoleHeader.Controls.Add(btnTray);
            pnlConsoleHeader.Controls.Add(btnMinimize);
            pnlConsoleHeader.Controls.Add(btnClose);

            // Modern Tab Navigation Bar
            pnlNavTabs = new Panel();
            pnlNavTabs.Dock = DockStyle.Top;
            pnlNavTabs.Height = 36;
            pnlNavTabs.BackColor = Ps2SlimColors.ChassisMatte;

            tabLogs = CreateTabButton("Consola & Registros", 0, 165);
            tabNetwork = CreateTabButton("Red & Servidor", 168, 145);
            tabGames = CreateTabButton("Juegos (PS2)", 316, 130);
            tabAbout = CreateTabButton("Acerca de", 449, 110);

            tabLogs.Click += delegate(object s, EventArgs ea) { SelectTab(tabLogs, pnlTabLogs); };
            tabNetwork.Click += delegate(object s, EventArgs ea) { SelectTab(tabNetwork, pnlTabNetwork); };
            tabGames.Click += delegate(object s, EventArgs ea) { RefreshGamesList(); SelectTab(tabGames, pnlTabGames); };
            tabAbout.Click += delegate(object s, EventArgs ea) { SelectTab(tabAbout, pnlTabAbout); };

            pnlNavTabs.Controls.Add(tabLogs);
            pnlNavTabs.Controls.Add(tabNetwork);
            pnlNavTabs.Controls.Add(tabGames);
            pnlNavTabs.Controls.Add(tabAbout);

            pnlContentHost = new Panel();
            pnlContentHost.Dock = DockStyle.Fill;
            pnlContentHost.BackColor = Ps2SlimColors.PanelDark;
            pnlContentHost.Padding = new Padding(8);

            BuildLogsTab();
            BuildNetworkTab();
            BuildGamesTab();
            BuildAboutTab();

            pnlContentHost.Controls.Add(pnlTabLogs);
            pnlContentHost.Controls.Add(pnlTabNetwork);
            pnlContentHost.Controls.Add(pnlTabGames);
            pnlContentHost.Controls.Add(pnlTabAbout);

            toolStrip1.Visible = false;
            this.Text = "OPL Server PS2 Slim v2.1";
            notifyIcon1.Text = "OPL Server PS2 Slim v2.1";
            notifyIcon1.BalloonTipTitle = "OPL Server PS2 Slim v2.1";
            statusStrip1.BackColor = Ps2SlimColors.ChassisMatte;
            statusStrip1.ForeColor = Ps2SlimColors.TextMuted;
            statusStrip1.SizingGrip = true;
            tsslblStatus.ForeColor = Ps2SlimColors.TextMuted;

            this.Controls.Add(pnlContentHost);
            this.Controls.Add(pnlNavTabs);
            this.Controls.Add(pnlConsoleHeader);
            pnlConsoleHeader.SendToBack();
            pnlNavTabs.SendToBack();
            pnlContentHost.BringToFront();
            statusStrip1.SendToBack();

            SelectTab(tabLogs, pnlTabLogs);

            ContextMenuStrip trayMenu = new ContextMenuStrip();
            trayMenu.Renderer = new Ps2SlimToolStripRenderer();
            trayMenu.Items.Add("Mostrar / Ocultar", null, delegate(object s, EventArgs ea)
            {
                if (this.Visible) tsbToTray_Click(null, null);
                else notifyIcon1_DoubleClick(null, null);
            });
            trayMenu.Items.Add("Iniciar / Detener Servidor", null, delegate(object s, EventArgs ea)
            {
                SetServerRunning(!isServerRunning);
            });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Salir", null, delegate(object s, EventArgs ea) { this.Close(); });
            notifyIcon1.ContextMenuStrip = trayMenu;
        }

        private ModernTabButton CreateTabButton(string text, int x, int width)
        {
            ModernTabButton btn = new ModernTabButton();
            btn.Text = text;
            btn.Location = new Point(x, 0);
            btn.Size = new Size(width, 36);
            return btn;
        }

        private void SelectTab(ModernTabButton activeTab, Panel activePanel)
        {
            tabLogs.IsSelected = (activeTab == tabLogs);
            tabNetwork.IsSelected = (activeTab == tabNetwork);
            tabGames.IsSelected = (activeTab == tabGames);
            tabAbout.IsSelected = (activeTab == tabAbout);

            tabLogs.Invalidate();
            tabNetwork.Invalidate();
            tabGames.Invalidate();
            tabAbout.Invalidate();

            pnlTabLogs.Visible = (activePanel == pnlTabLogs);
            pnlTabNetwork.Visible = (activePanel == pnlTabNetwork);
            pnlTabGames.Visible = (activePanel == pnlTabGames);
            pnlTabAbout.Visible = (activePanel == pnlTabAbout);
            activePanel.BringToFront();
        }

        private void BuildLogsTab()
        {
            pnlTabLogs = new Panel();
            pnlTabLogs.Dock = DockStyle.Fill;
            pnlTabLogs.BackColor = Ps2SlimColors.PanelDark;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 40;
            bar.BackColor = Ps2SlimColors.PanelDark;

            btnToggleLog = CreateChromeButton("Log: ON", new Point(0, 6), new Size(88, 28), Ps2SlimColors.CardBg);
            btnToggleLog.Click += delegate(object s, EventArgs ea)
            {
                tsbEnableLog.Checked = !tsbEnableLog.Checked;
                SyncModernLogButtons();
            };

            btnToggleAutoScroll = CreateChromeButton("Auto-Scroll", new Point(94, 6), new Size(96, 28), Ps2SlimColors.CardBg);
            btnToggleAutoScroll.Click += delegate(object s, EventArgs ea)
            {
                tsbAutoScroll.Checked = !tsbAutoScroll.Checked;
                SyncModernLogButtons();
            };

            btnFilterInfo = CreateChromeButton("Info", new Point(206, 6), new Size(58, 28), Ps2SlimColors.CardBg);
            btnFilterInfo.Click += delegate(object s, EventArgs ea) { tsbLogInfo.Checked = !tsbLogInfo.Checked; SyncModernLogButtons(); };

            btnFilterWarn = CreateChromeButton("Warn", new Point(268, 6), new Size(62, 28), Ps2SlimColors.CardBg);
            btnFilterWarn.AccentColor = Ps2SlimColors.WarnAmber;
            btnFilterWarn.Click += delegate(object s, EventArgs ea) { tsbLogWarn.Checked = !tsbLogWarn.Checked; SyncModernLogButtons(); };

            btnFilterError = CreateChromeButton("Error", new Point(334, 6), new Size(62, 28), Ps2SlimColors.CardBg);
            btnFilterError.AccentColor = Ps2SlimColors.LedRed;
            btnFilterError.Click += delegate(object s, EventArgs ea) { tsbLogError.Checked = !tsbLogError.Checked; SyncModernLogButtons(); };

            btnFilterDebug = CreateChromeButton("Debug", new Point(400, 6), new Size(66, 28), Ps2SlimColors.CardBg);
            btnFilterDebug.Click += delegate(object s, EventArgs ea) { tsbLogDebug.Checked = !tsbLogDebug.Checked; SyncModernLogButtons(); };

            btnClearLog = CreateChromeButton("Limpiar registros", new Point(bar.Width - 126, 6), new Size(126, 28), Ps2SlimColors.CardBg);
            btnClearLog.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnClearLog.Click += tsbClearLog_Click;

            bar.Controls.Add(btnToggleLog);
            bar.Controls.Add(btnToggleAutoScroll);
            bar.Controls.Add(btnFilterInfo);
            bar.Controls.Add(btnFilterWarn);
            bar.Controls.Add(btnFilterError);
            bar.Controls.Add(btnFilterDebug);
            bar.Controls.Add(btnClearLog);

            Panel listFrame = new Panel();
            listFrame.Dock = DockStyle.Fill;
            listFrame.Padding = new Padding(1);
            listFrame.BackColor = Ps2SlimColors.ChassisBorder;

            lstvwLog.Parent = null;
            lstvwLog.Dock = DockStyle.Fill;
            Ps2SlimGraphics.ConfigureDarkListView(lstvwLog, true);
            listFrame.Controls.Add(lstvwLog);

            pnlTabLogs.Controls.Add(listFrame);
            pnlTabLogs.Controls.Add(bar);
        }

        private void BuildNetworkTab()
        {
            pnlTabNetwork = new Panel();
            pnlTabNetwork.Dock = DockStyle.Fill;
            pnlTabNetwork.BackColor = Ps2SlimColors.PanelDark;
            pnlTabNetwork.Padding = new Padding(14);

            Panel card = new Panel();
            card.Location = new Point(14, 14);
            card.Size = new Size(740, 270);
            card.BackColor = Ps2SlimColors.CardBg;

            Label title = new Label();
            title.Text = "Configuración de Red y Carpeta Compartida (SMB)";
            title.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            title.ForeColor = Ps2SlimColors.Ps2Cyan;
            title.Location = new Point(18, 16);
            title.AutoSize = true;
            card.Controls.Add(title);

            txtNetIp = AddConfigField(card, "IP de escucha (0.0.0.0 = todas):", 58, 220);
            txtNetPort = AddConfigField(card, "Puerto TCP SMB (por defecto 1024):", 98, 120);
            txtNetShareName = AddConfigField(card, "Nombre del recurso compartido:", 138, 220);
            txtNetSharePath = AddConfigField(card, "Ruta de la carpeta de juegos:", 178, 360);

            btnNetBrowse = CreateChromeButton("Examinar...", new Point(604, 175), new Size(106, 28), Ps2SlimColors.PanelDark);
            btnNetBrowse.Click += delegate(object s, EventArgs ea)
            {
                tsbSelectFolder_Click(s, ea);
                txtNetSharePath.Text = sharePath;
                RefreshGamesList();
            };

            btnNetSave = CreateChromeButton("Guardar cambios", new Point(18, 224), new Size(140, 32), Ps2SlimColors.Ps2Blue);
            btnNetSave.IsActive = true;
            btnNetSave.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            btnNetSave.Click += delegate(object s, EventArgs ea) { ApplyNetworkTabSettings(); };

            btnNetOpenFolder = CreateChromeButton("Abrir carpeta PS2", new Point(168, 224), new Size(140, 32), Ps2SlimColors.PanelDark);
            btnNetOpenFolder.Click += delegate(object s, EventArgs ea)
            {
                if (Directory.Exists(sharePath))
                {
                    System.Diagnostics.Process.Start("explorer.exe", sharePath);
                }
            };

            card.Controls.Add(btnNetBrowse);
            card.Controls.Add(btnNetSave);
            card.Controls.Add(btnNetOpenFolder);
            pnlTabNetwork.Controls.Add(card);
        }

        private TextBox AddConfigField(Panel parent, string labelText, int y, int boxWidth)
        {
            Label lbl = new Label();
            lbl.Text = labelText;
            lbl.Location = new Point(18, y + 3);
            lbl.Size = new Size(215, 20);
            lbl.ForeColor = Ps2SlimColors.TextMuted;
            lbl.Font = new Font("Segoe UI", 9f, FontStyle.Regular);

            TextBox tb = new TextBox();
            tb.Location = new Point(236, y);
            tb.Size = new Size(boxWidth, 24);
            tb.BackColor = Ps2SlimColors.InputBg;
            tb.ForeColor = Ps2SlimColors.TextPrimary;
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.Font = new Font("Consolas", 9.5f, FontStyle.Regular);

            parent.Controls.Add(lbl);
            parent.Controls.Add(tb);
            return tb;
        }

        private void ApplyNetworkTabSettings()
        {
            if (isServerRunning)
            {
                MessageBox.Show("Detén el servidor antes de cambiar la configuración de red.", "OPL Server", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            IPAddress parsedIp;
            if (!IPAddress.TryParse(txtNetIp.Text.Trim(), out parsedIp))
            {
                MessageBox.Show("La IP ingresada no es válida.", "IP inválida", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                return;
            }

            int parsedPort;
            if (!int.TryParse(txtNetPort.Text.Trim(), out parsedPort) || parsedPort <= 0 || parsedPort > 65535)
            {
                MessageBox.Show("El puerto debe estar entre 1 y 65535.", "Puerto inválido", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                return;
            }

            string newShare = txtNetShareName.Text.Trim();
            if (string.IsNullOrEmpty(newShare)) newShare = "PS2";

            string newPath = txtNetSharePath.Text.Trim();
            if (string.IsNullOrEmpty(newPath) || !Directory.Exists(newPath))
            {
                MessageBox.Show("La carpeta compartida especificada no existe.", "Carpeta inválida", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                return;
            }

            serverIpSetting = parsedIp.ToString();
            serverAddress = parsedIp;
            serverPort = parsedPort;
            tstbPort.Text = serverPort.ToString();
            shareName = newShare;
            sharePath = newPath;

            saveSettings();
            UpdateStatusLabel();
            RefreshGamesList();
            addLogList(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "Information", "Config", "Configuración guardada: \\\\" + serverIpSetting + "\\" + shareName + ":" + serverPort);
        }

        private void BuildGamesTab()
        {
            pnlTabGames = new Panel();
            pnlTabGames.Dock = DockStyle.Fill;
            pnlTabGames.BackColor = Ps2SlimColors.PanelDark;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 40;
            bar.BackColor = Ps2SlimColors.PanelDark;

            lblGamesSummary = new Label();
            lblGamesSummary.Location = new Point(2, 10);
            lblGamesSummary.AutoSize = true;
            lblGamesSummary.ForeColor = Ps2SlimColors.TextMuted;
            lblGamesSummary.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            lblGamesSummary.Text = "Escaneando carpetas DVD y CD...";

            ModernButton btnRefreshGames = CreateChromeButton("Actualizar lista", new Point(bar.Width - 130, 6), new Size(130, 28), Ps2SlimColors.CardBg);
            btnRefreshGames.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRefreshGames.Click += delegate(object s, EventArgs ea) { RefreshGamesList(); };

            bar.Controls.Add(lblGamesSummary);
            bar.Controls.Add(btnRefreshGames);

            Panel frame = new Panel();
            frame.Dock = DockStyle.Fill;
            frame.Padding = new Padding(1);
            frame.BackColor = Ps2SlimColors.ChassisBorder;

            lstvwGames = new ListView();
            lstvwGames.Dock = DockStyle.Fill;
            lstvwGames.View = View.Details;
            lstvwGames.Columns.Add("Archivo / ISO", 480);
            lstvwGames.Columns.Add("Tipo", 80);
            lstvwGames.Columns.Add("Tamaño", 100);
            Ps2SlimGraphics.ConfigureDarkListView(lstvwGames, false);
            frame.Controls.Add(lstvwGames);

            pnlTabGames.Controls.Add(frame);
            pnlTabGames.Controls.Add(bar);
        }

        private void RefreshGamesList()
        {
            if (lstvwGames == null) return;
            lstvwGames.Items.Clear();

            int count = 0;
            string[] subDirs = new string[] { "DVD", "CD" };
            foreach (string sub in subDirs)
            {
                string dir = Path.Combine(sharePath, sub);
                if (!Directory.Exists(dir)) continue;

                string[] files = Directory.GetFiles(dir, "*.*");
                foreach (string file in files)
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".iso" && ext != ".zso" && ext != ".bin" && ext != ".cue") continue;

                    FileInfo fi = new FileInfo(file);
                    double sizeMb = fi.Length / (1024.0 * 1024.0);
                    string sizeText = (sizeMb >= 1024.0)
                        ? string.Format("{0:0.00} GB", sizeMb / 1024.0)
                        : string.Format("{0:0.0} MB", sizeMb);

                    ListViewItem item = new ListViewItem(fi.Name);
                    item.SubItems.Add(sub);
                    item.SubItems.Add(sizeText);
                    lstvwGames.Items.Add(item);
                    count++;
                }
            }

            if (lblGamesSummary != null)
            {
                lblGamesSummary.Text = string.Format("{0} juego(s) encontrado(s) en {1}", count, sharePath);
            }
        }

        private void BuildAboutTab()
        {
            pnlTabAbout = new Panel();
            pnlTabAbout.Dock = DockStyle.Fill;
            pnlTabAbout.BackColor = Ps2SlimColors.PanelDark;
            pnlTabAbout.Padding = new Padding(14);

            Panel card = new Panel();
            card.Location = new Point(14, 14);
            card.Size = new Size(760, 275);
            card.BackColor = Ps2SlimColors.CardBg;

            Label h1 = new Label();
            h1.Text = "OPL Server  —  PS2 Slim Edition v2.1 (.NET 8)";
            h1.Font = new Font("Segoe UI", 12.5f, FontStyle.Bold);
            h1.ForeColor = Ps2SlimColors.Ps2Cyan;
            h1.Location = new Point(20, 18);
            h1.AutoSize = true;

            Label modAuthor = new Label();
            modAuthor.Text = "Edición / Fork por: Firewar";
            modAuthor.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            modAuthor.ForeColor = Ps2SlimColors.TextPrimary;
            modAuthor.Location = new Point(20, 50);
            modAuthor.AutoSize = true;

            LinkLabel modEmail = new LinkLabel();
            modEmail.Text = "firewar7049@gmail.com";
            modEmail.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            modEmail.LinkColor = Ps2SlimColors.Ps2Cyan;
            modEmail.ActiveLinkColor = Color.White;
            modEmail.Location = new Point(20, 72);
            modEmail.AutoSize = true;
            modEmail.LinkClicked += delegate(object s, LinkLabelLinkClickedEventArgs ea)
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("mailto:firewar7049@gmail.com") { UseShellExecute = true });
            };

            Label desc = new Label();
            desc.Text = "Mejoras incluidas: Interfaz PS2 Slim con pestañas, botones modernos, visor de logs con badges,\n" +
                        "migración a .NET 8 autocontenido, enlace a IP específica (ServerIP / ShareName) y corrección de bugs.\n\n" +
                        "Créditos originales:\n" +
                        "• OPL-Server por MaRioLo (github.com/elmariolo/OPL-Server)\n" +
                        "• SMBLibrary por Tal Aloni";
            desc.Font = new Font("Segoe UI", 9.25f, FontStyle.Regular);
            desc.ForeColor = Ps2SlimColors.TextMuted;
            desc.Location = new Point(20, 104);
            desc.Size = new Size(720, 108);

            ModernButton btnClassicAbout = CreateChromeButton("Ver créditos originales", new Point(20, 222), new Size(170, 32), Ps2SlimColors.PanelDark);
            btnClassicAbout.Click += tsbAbout_Click;

            ModernButton btnUpstream = CreateChromeButton("Repo original (GitHub)", new Point(200, 222), new Size(170, 32), Ps2SlimColors.PanelDark);
            btnUpstream.Click += delegate(object s, EventArgs ea)
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/elmariolo/OPL-Server") { UseShellExecute = true });
            };

            card.Controls.Add(h1);
            card.Controls.Add(modAuthor);
            card.Controls.Add(modEmail);
            card.Controls.Add(desc);
            card.Controls.Add(btnClassicAbout);
            card.Controls.Add(btnUpstream);
            pnlTabAbout.Controls.Add(card);
        }

        private void SyncModernLogButtons()
        {
            if (btnToggleLog == null) return;

            btnToggleLog.Text = logEnabled ? "Log: ON" : "Log: OFF";
            btnToggleLog.IsActive = logEnabled;
            btnToggleLog.Invalidate();

            btnToggleAutoScroll.IsActive = autoScrollLog;
            btnToggleAutoScroll.Invalidate();

            btnFilterInfo.IsActive = logLvlInfo;
            btnFilterInfo.Invalidate();

            btnFilterWarn.IsActive = logLvlWarn;
            btnFilterWarn.Invalidate();

            btnFilterError.IsActive = logLvlError;
            btnFilterError.Invalidate();

            btnFilterDebug.IsActive = logLvlDebug;
            btnFilterDebug.Invalidate();
        }

        private ModernButton CreateChromeButton(string text, Point location, Size size, Color backColor)
        {
            ModernButton btn = new ModernButton();
            btn.Text = text;
            btn.Location = location;
            btn.Size = size;
            btn.BackColor = backColor;
            return btn;
        }

        private void AttachDragHandlers(Control ctrl)
        {
            ctrl.MouseDown += delegate(object s, MouseEventArgs ea)
            {
                if (ea.Button == MouseButtons.Left)
                {
                    isDraggingWindow = true;
                    dragStartPoint = this.PointToClient(Cursor.Position);
                }
            };
            ctrl.MouseMove += delegate(object s, MouseEventArgs ea)
            {
                if (isDraggingWindow)
                {
                    Point screenPos = Cursor.Position;
                    this.Location = new Point(screenPos.X - dragStartPoint.X, screenPos.Y - dragStartPoint.Y);
                }
            };
            ctrl.MouseUp += delegate(object s, MouseEventArgs ea)
            {
                isDraggingWindow = false;
            };
        }

        public void addLogList(string time, string seve, string source, string messg)
        {
            if (!logEnabled || this.IsDisposed) return;

            if (lstvwLog.InvokeRequired)
            {
                if (!this.IsHandleCreated) return;
                addLog tmplog = new addLog(addLogList);
                this.BeginInvoke(tmplog, time, seve, source, messg);
            }
            else
            {
                if (lstvwLog.Items.Count >= MaxLogItems)
                {
                    lstvwLog.Items.RemoveAt(0);
                }

                ListViewItem item = new ListViewItem(time);
                item.SubItems.Add(seve);
                item.SubItems.Add(source);
                item.SubItems.Add(messg);

                lstvwLog.Items.Add(item);
                if (autoScrollLog) item.EnsureVisible();
            }
        }

        private void tsbToTray_Click(object sender, EventArgs e)
        {
            this.Hide();
            notifyIcon1.Visible = true;
            if (!silentMode)
            {
                if (isServerRunning)
                    notifyIcon1.ShowBalloonTip(1, "OPL Server", "Server is RUNNING on port " + serverPort, ToolTipIcon.None);
                else
                    notifyIcon1.ShowBalloonTip(1, "OPL Server", "Server is STOPPED", ToolTipIcon.None);
            }
        }

        private void notifyIcon1_DoubleClick(object sender, EventArgs e)
        {
            allowshowdisplay = true;
            this.Show();
            notifyIcon1.Visible = false;
        }

        #endregion

        #region SMBServer Methods

        void mainInit()
        {
            if (m_server != null)
            {
                m_server.Stop();
            }
            if (m_logWriter != null)
            {
                m_logWriter.CloseLogFile();
            }

            users.Clear();
            users.Add("Guest", "");
            authenticationMechanism = new IndependentNTLMAuthenticationProvider(users.GetUserPassword);

            List<ShareSettings> sharesSettings = new List<ShareSettings>();
            ShareSettings itemtoshare = new ShareSettings(shareName, sharePath, new List<string>() { "Guest" }, new List<string>() { "Guest" });
            sharesSettings.Add(itemtoshare);

            SMBShareCollection shares = new SMBShareCollection();
            foreach (ShareSettings shareSettings in sharesSettings)
            {
                FileSystemShare share = InitializeShare(shareSettings);
                shares.Add(share);
            }

            GSSProvider securityProvider = new GSSProvider(authenticationMechanism);
            m_server = new SMBLibrary.Server.SMBServer(shares, securityProvider);

            m_logWriter = new LogWriter();
        }

        void setServerPort(int servPort)
        {
            SMBLibrary.Client.SMB1Client.DirectTCPPort = servPort;
            SMBLibrary.Client.SMB2Client.DirectTCPPort = servPort;
            m_server.DirectTCPPort = servPort;
        }

        void serverStart()
        {
            enableLog(false);

            mainInit();

            enableLog(logEnabled);

            setServerPort(serverPort);

            m_logWriter.CloseLogFile();

            try
            {
                m_server.Start(serverAddress, transportType, true, false);
                addLogList(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "Information", "Server", "Server started at " + serverAddress.ToString() + ":" + serverPort + " (Share: " + shareName + ")");
            }
            catch (Exception ex)
            {
                addLogList(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "Error", "Server", "Can't start server at port " + serverPort + ": " + ex.Message);
                m_logWriter.CloseLogFile();
                m_server.Stop();
                throw;
            }
        }

        void serverStop()
        {
            try
            {
                m_server.Stop();
                addLogList(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "Information", "Server", "Server stop");
            }
            catch (Exception ex)
            {
                addLogList(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), "Error", "Server", "Error trying to stop server");
                MessageBox.Show(ex.Message, "Error trying to stop server");
            }
        }

        void enableLog(bool val)
        {
            if (val)
            {
                try
                {
                    m_server.LogEntryAdded += m_server_LogEntryAdded;
                }
                catch { }
                lstvwLog.Enabled = true;
            }
            else
            {
                try
                {
                    m_server.LogEntryAdded -= m_server_LogEntryAdded;
                }
                catch { }
                lstvwLog.Enabled = false;
            }
        }

        void m_server_LogEntryAdded(object sender, LogEntry e)
        {
            if (e.Severity == Severity.Critical && logLvlCritical == false) return;
            if (e.Severity == Severity.Debug && logLvlDebug == false) return;
            if (e.Severity == Severity.Error && logLvlError == false) return;
            if (e.Severity == Severity.Information && logLvlInfo == false) return;
            if (e.Severity == Severity.Trace && logLvlTrace == false) return;
            if (e.Severity == Severity.Verbose && logLvlVerbose == false) return;
            if (e.Severity == Severity.Warning && logLvlWarn == false) return;

            addLogList(e.Time.ToString("yyyy-MM-dd HH:mm:ss"),e.Severity.ToString(),e.Source,e.Message);
        }        

        public static FileSystemShare InitializeShare(ShareSettings shareSettings)
        {
            string shareName = shareSettings.ShareName;
            string sharePath = shareSettings.SharePath;
            List<string> readAccess = shareSettings.ReadAccess;
            List<string> writeAccess = shareSettings.WriteAccess;
            FileSystemShare share = new FileSystemShare(shareName, new NTDirectoryFileSystem(sharePath));
            share.AccessRequested += delegate(object sender, AccessRequestArgs args)
            {
                bool hasReadAccess = Contains(readAccess, "Users") || Contains(readAccess, args.UserName);
                bool hasWriteAccess = Contains(writeAccess, "Users") || Contains(writeAccess, args.UserName);
                if (args.RequestedAccess == FileAccess.Read)
                {
                    args.Allow = hasReadAccess;
                }
                else if (args.RequestedAccess == FileAccess.Write)
                {
                    args.Allow = hasWriteAccess;
                }
                else // FileAccess.ReadWrite
                {
                    args.Allow = hasReadAccess && hasWriteAccess;
                }
            };
            return share;
        }

        public static bool Contains(List<string> list, string value)
        {
            return (IndexOf(list, value) >= 0);
        }

        public static int IndexOf(List<string> list, string value)
        {
            for (int index = 0; index < list.Count; index++)
            {
                if (string.Equals(list[index], value, StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }
            }
            return -1;
        }

        #endregion

        #region Toolbar Events

        private void tsbAutoScroll_CheckStateChanged(object sender, EventArgs e)
        {
            if (isLoadingSettings) return;
            autoScrollLog = tsbAutoScroll.Checked;
            saveSettings();
        }

        private void UpdateServerUiState(bool isRunning)
        {
            if (isRunning)
            {
                tsbServerState.Image = Properties.Resources.stop;
                tsbServerState.Text = "Server is running (press to stop)";
                tstbPort.Enabled = false;
                tsbSelectFolder.Enabled = false;
                if (btnPower != null)
                {
                    btnPower.Text = "STOP";
                    btnPower.AccentColor = Ps2SlimColors.LedGreen;
                    btnPower.IsActive = true;
                    btnPower.Invalidate();
                }
                if (btnNetSave != null) btnNetSave.Enabled = false;
                if (btnNetBrowse != null) btnNetBrowse.Enabled = false;
            }
            else
            {
                tsbServerState.Image = Properties.Resources.start;
                tsbServerState.Text = "Server is stopped (press to start)";
                tstbPort.Enabled = true;
                tsbSelectFolder.Enabled = true;
                if (btnPower != null)
                {
                    btnPower.Text = "POWER ON";
                    btnPower.IsActive = false;
                    btnPower.Invalidate();
                }
                if (btnNetSave != null) btnNetSave.Enabled = true;
                if (btnNetBrowse != null) btnNetBrowse.Enabled = true;
            }

            if (tsbServerState.Checked != isRunning)
            {
                tsbServerState.Checked = isRunning;
            }
            if (pnlConsoleHeader != null)
            {
                pnlConsoleHeader.Invalidate();
            }
        }

        private void SetServerRunning(bool start)
        {
            if (start == isServerRunning) return;

            if (start)
            {
                try
                {
                    serverStart();
                    isServerRunning = true;
                    UpdateServerUiState(true);
                }
                catch (Exception ex)
                {
                    isServerRunning = false;
                    UpdateServerUiState(false);
                    MessageBox.Show(ex.Message, "Error trying to start server");
                }
            }
            else
            {
                serverStop();
                isServerRunning = false;
                UpdateServerUiState(false);
            }
        }

        private void tsbServerState_CheckedChanged(object sender, EventArgs e)
        {
            SetServerRunning(tsbServerState.Checked);
        }

        private void tsbEnableLog_CheckedChanged(object sender, EventArgs e)
        {
            if (isLoadingSettings) return;
            logEnabled = tsbEnableLog.Checked;
            enableLog(logEnabled);
            saveSettings();            
        }

        private void tsbClearLog_Click(object sender, EventArgs e)
        {
            lstvwLog.Items.Clear();
        }

        private void tstbPort_Leave(object sender, EventArgs e)
        {
            int finalport;

            if (int.TryParse(tstbPort.Text, out finalport) && finalport > 0 && finalport <= 65535)
            {
                setServerPort(finalport);
                tstbPort.Text = finalport.ToString();
                serverPort = finalport;
                saveSettings();
            }
            else
            {
                MessageBox.Show("The server port has to be a number between 1 and 65535", "Server port range", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                tstbPort.Text = serverPort.ToString();
                tstbPort.Focus();
            }
        }

        private void tsbLogInfo_CheckedChanged(object sender, EventArgs e)
        {
            if (isLoadingSettings) return;
            logLvlInfo = tsbLogInfo.Checked;
            saveSettings();
        }

        private void tsbLogWarn_CheckedChanged(object sender, EventArgs e)
        {
            if (isLoadingSettings) return;
            logLvlWarn = tsbLogWarn.Checked;
            saveSettings();
        }

        private void tsbLogError_CheckedChanged(object sender, EventArgs e)
        {
            if (isLoadingSettings) return;
            logLvlError = tsbLogError.Checked;
            saveSettings();
        }

        private void tsbLogCritical_CheckedChanged(object sender, EventArgs e)
        {
            if (isLoadingSettings) return;
            logLvlCritical = tsbLogCritical.Checked;
            saveSettings();
        }

        private void tsbLogTrace_CheckedChanged(object sender, EventArgs e)
        {
            if (isLoadingSettings) return;
            logLvlTrace = tsbLogTrace.Checked;
            saveSettings();
        }

        private void tsbLogDebug_CheckedChanged(object sender, EventArgs e)
        {
            if (isLoadingSettings) return;
            logLvlDebug = tsbLogDebug.Checked;
            saveSettings();
        }

        private void tsbLogVerbose_CheckedChanged(object sender, EventArgs e)
        {
            if (isLoadingSettings) return;
            logLvlVerbose = tsbLogVerbose.Checked;
            saveSettings();
        }

        private void tsbAbout_Click(object sender, EventArgs e)
        {
            frmAbout tmpFrm = new frmAbout();
            tmpFrm.ShowDialog(this);
        }

        private void tsbSelectFolder_Click(object sender, EventArgs e)
        {
            using (var fbd = new FolderBrowserDialog())
            {
                DialogResult result = fbd.ShowDialog();

                if (result == DialogResult.OK && !string.IsNullOrEmpty(fbd.SelectedPath))
                {
                    sharePath = fbd.SelectedPath;
                    saveSettings();
                    UpdateStatusLabel();
                }
            }
        }

        #endregion

        #region Settings Functions

        private bool getBoolSetting(string key, bool defaultValue)
        {
            string val = getSetting(key);
            if (val == "1") return true;
            if (val == "0") return false;
            return defaultValue;
        }

        private void UpdateStatusLabel()
        {
            string host = (serverAddress.Equals(IPAddress.Any)) ? "0.0.0.0" : serverAddress.ToString();
            string text = "Share: \\\\" + host + "\\" + shareName + " -> " + sharePath;
            tsslblStatus.Text = text;
            if (lblShareBanner != null)
            {
                lblShareBanner.Text = text + "   |   Port: " + serverPort;
            }
        }

        private void loadSettings()
        {
            isLoadingSettings = true;

            string savedSharePath = getSetting("SharePath");
            if (savedSharePath != "") sharePath = savedSharePath;

            string savedShareName = getSetting("ShareName");
            if (savedShareName != "") shareName = savedShareName;

            string savedServerIp = getSetting("ServerIP");
            IPAddress parsedIp;
            if (savedServerIp != "" && IPAddress.TryParse(savedServerIp, out parsedIp))
            {
                serverIpSetting = parsedIp.ToString();
                serverAddress = parsedIp;
            }
            UpdateStatusLabel();

            int parsedPort;
            if (int.TryParse(getSetting("ServerPort"), out parsedPort) && parsedPort > 0 && parsedPort <= 65535)
            {
                serverPort = parsedPort;
            }
            tstbPort.Text = serverPort.ToString();

            logEnabled = getBoolSetting("EnableLog", false);
            tsbEnableLog.Checked = logEnabled;

            autoScrollLog = getBoolSetting("AutoScroll", false);
            tsbAutoScroll.Checked = autoScrollLog;

            logLvlCritical = getBoolSetting("LogCritical", false);
            tsbLogCritical.Checked = logLvlCritical;

            logLvlDebug = getBoolSetting("LogDebug", false);
            tsbLogDebug.Checked = logLvlDebug;

            logLvlError = getBoolSetting("LogError", false);
            tsbLogError.Checked = logLvlError;

            logLvlInfo = getBoolSetting("LogInfo", false);
            tsbLogInfo.Checked = logLvlInfo;

            logLvlTrace = getBoolSetting("LogTrace", false);
            tsbLogTrace.Checked = logLvlTrace;

            logLvlVerbose = getBoolSetting("LogVerbose", false);
            tsbLogVerbose.Checked = logLvlVerbose;

            logLvlWarn = getBoolSetting("LogWarn", false);
            tsbLogWarn.Checked = logLvlWarn;

            if (txtNetIp != null) txtNetIp.Text = serverIpSetting;
            if (txtNetPort != null) txtNetPort.Text = serverPort.ToString();
            if (txtNetShareName != null) txtNetShareName.Text = shareName;
            if (txtNetSharePath != null) txtNetSharePath.Text = sharePath;
            SyncModernLogButtons();

            isLoadingSettings = false;
        }

        private void saveSettings()
        {
            if (isLoadingSettings) return;

            setSetting("SharePath", sharePath);
            setSetting("ShareName", shareName);
            setSetting("ServerIP", serverIpSetting);
            setSetting("ServerPort", serverPort.ToString());
            setSetting("EnableLog", logEnabled ? "1" : "0");
            setSetting("AutoScroll", autoScrollLog ? "1" : "0");
            setSetting("LogCritical", logLvlCritical ? "1" : "0");
            setSetting("LogDebug", logLvlDebug ? "1" : "0");
            setSetting("LogError", logLvlError ? "1" : "0");
            setSetting("LogInfo", logLvlInfo ? "1" : "0");
            setSetting("LogTrace", logLvlTrace ? "1" : "0");
            setSetting("LogVerbose", logLvlVerbose ? "1" : "0");
            setSetting("LogWarn", logLvlWarn ? "1" : "0");
        }

        private string getSetting(string key)
        {
            try
            {
                var appSettings = ConfigurationManager.AppSettings;
                string result = appSettings[key] ?? "";
                return result;
            }
            catch (ConfigurationErrorsException) { }
            return "";
        }

        private void setSetting(string key, string value)
        {
            try
            {
                var configFile = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.None);
                var settings = configFile.AppSettings.Settings;
                if (settings[key] == null)
                {
                    settings.Add(key, value);
                }
                else
                {
                    settings[key].Value = value;
                }
                configFile.Save(ConfigurationSaveMode.Modified);
                ConfigurationManager.RefreshSection(configFile.AppSettings.SectionInformation.Name);
            }
            catch (ConfigurationErrorsException){}
        }

        #endregion

    }
}
