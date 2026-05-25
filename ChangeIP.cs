using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using Microsoft.Win32;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ChangeIP
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
                {
                    LogError(e.Exception);
                    MessageBox.Show(e.Exception.Message, "ChangeIP", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    LogError(e.ExceptionObject as Exception);
                };
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                LogError(ex);
                MessageBox.Show(ex.Message, "ChangeIP", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void LogError(Exception ex)
        {
            if (ex == null)
            {
                return;
            }

            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ChangeIP");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "ChangeIP.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + ex + Environment.NewLine + Environment.NewLine,
                    Encoding.UTF8);
            }
            catch
            {
            }
        }
    }

    public sealed class NetworkProfile
    {
        public string Name { get; set; }
        public string InterfaceAlias { get; set; }
        public bool UseDhcp { get; set; }
        public string IPAddress { get; set; }
        public string SubnetMask { get; set; }
        public string Gateway { get; set; }
        public string DnsServers { get; set; }
    }

    internal sealed class NetworkConfigSnapshot
    {
        public string InterfaceName { get; set; }
        public string Description { get; set; }
        public string Status { get; set; }
        public bool DhcpEnabled { get; set; }
        public string ConfiguredIPAddress { get; set; }
        public string ConfiguredSubnetMask { get; set; }
        public string ActiveIPAddress { get; set; }
        public string ActiveSubnetMask { get; set; }
        public string Gateway { get; set; }
        public string DnsServers { get; set; }
        public string ActiveDnsServers { get; set; }
    }

    internal sealed class MainForm : Form
    {
        private enum ThemeMode
        {
            System,
            Light,
            Dark
        }

        private static Color AppBackground = Color.FromArgb(245, 247, 250);
        private static Color Surface = Color.White;
        private static Color InputBack = Color.FromArgb(249, 250, 252);
        private static Color HeaderBack = Color.FromArgb(238, 242, 247);
        private static Color Border = Color.FromArgb(215, 221, 230);
        private static Color Primary = Color.FromArgb(37, 99, 235);
        private static Color PrimaryDark = Color.FromArgb(29, 78, 216);
        private static Color TextColor = Color.FromArgb(24, 31, 42);
        private static Color MutedText = Color.FromArgb(90, 100, 115);
        private static Color Danger = Color.FromArgb(185, 28, 28);
        private static Color DangerBorder = Color.FromArgb(248, 180, 180);
        private static Color SelectionBack = Color.FromArgb(219, 234, 254);
        private static Color StatusBack = Color.FromArgb(238, 242, 247);

        private readonly string profilesPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ChangeIP",
            "profiles.json");

        private readonly ComboBox interfaceCombo = new ComboBox();
        private readonly Label currentInterfaceNameLabel = new Label();
        private readonly Label currentInterfaceDescriptionLabel = new Label();
        private readonly Label currentInterfaceStatusLabel = new Label();
        private readonly DataGridView currentConfigGrid = new DataGridView();
        private readonly TextBox profileNameText = new TextBox();
        private readonly CheckBox dhcpCheck = new CheckBox();
        private readonly TextBox ipText = new TextBox();
        private readonly TextBox maskText = new TextBox();
        private readonly TextBox cidrText = new TextBox();
        private readonly TextBox gatewayText = new TextBox();
        private readonly TextBox primaryDnsText = new TextBox();
        private readonly TextBox secondaryDnsText = new TextBox();
        private readonly ListBox profilesList = new ListBox();
        private readonly StatusStrip statusStrip = new StatusStrip();
        private readonly ToolStripStatusLabel statusLabel = new ToolStripStatusLabel();
        private readonly MenuStrip menuStrip = new MenuStrip();
        private readonly ToolStripMenuItem systemThemeMenuItem = new ToolStripMenuItem("Systeme");
        private readonly ToolStripMenuItem lightThemeMenuItem = new ToolStripMenuItem("Clair");
        private readonly ToolStripMenuItem darkThemeMenuItem = new ToolStripMenuItem("Sombre");
        private readonly Button applyButton = new Button();
        private readonly Button newProfileButton = new Button();
        private readonly Button saveButton = new Button();
        private readonly Button applyProfileButton = new Button();
        private readonly Button deleteProfileButton = new Button();
        private readonly Button copyCurrentButton = new Button();
        private readonly Button duplicateProfileButton = new Button();

        private List<NetworkProfile> profiles = new List<NetworkProfile>();
        private List<NetworkInterface> networkInterfaces = new List<NetworkInterface>();
        private bool syncingSubnetFields;
        private string lastSubnetInput = "mask";
        private ThemeMode currentThemeMode = ThemeMode.System;

        public MainForm()
        {
            Text = "ChangeIP";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(980, 660);
            Size = new Size(1120, 740);
            Font = new Font("Segoe UI", 9.5F);
            LoadApplicationIcon();

            BuildUi();
            ApplyTheme();
            SystemEvents.UserPreferenceChanged += SystemEvents_UserPreferenceChanged;
            FormClosed += delegate { SystemEvents.UserPreferenceChanged -= SystemEvents_UserPreferenceChanged; };
            LoadProfiles();
            RefreshProfilesList();
            Shown += delegate
            {
                BeginInvoke(new Action(delegate
                {
                    WarnIfNotAdministrator();
                    RefreshInterfaces();
                }));
            };
        }

        private void LoadApplicationIcon()
        {
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ChangeIP.ico"))
                {
                    if (stream != null)
                    {
                        Icon = new Icon(stream);
                    }
                }
            }
            catch
            {
            }
        }

        private void BuildUi()
        {
            BuildMenu();

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(18, 18, 18, 8),
                BackColor = AppBackground
            };
            root.Top = menuStrip.Height;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(root);
            Controls.Add(menuStrip);
            BuildStatusBar();
            Controls.Add(statusStrip);
            MainMenuStrip = menuStrip;

            var topPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = AppBackground,
                Padding = new Padding(0, 8, 0, 8)
            };
            root.Controls.Add(topPanel, 0, 0);
            root.SetColumnSpan(topPanel, 2);

            topPanel.Controls.Add(new Label
            {
                Name = "AppTitleLabel",
                Text = "ChangeIP",
                AutoSize = false,
                Width = 115,
                Height = 34,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI Semibold", 15F),
                ForeColor = TextColor,
                Margin = new Padding(0, 0, 16, 0)
            });
            topPanel.Controls.Add(new Label { Text = "Interface", AutoSize = true, Padding = new Padding(0, 8, 6, 0), ForeColor = MutedText });
            interfaceCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            interfaceCombo.Width = 240;
            interfaceCombo.Height = 30;
            interfaceCombo.FlatStyle = FlatStyle.Flat;
            interfaceCombo.Margin = new Padding(0, 1, 8, 0);
            interfaceCombo.SelectedIndexChanged += delegate { RefreshCurrentConfiguration(); };
            topPanel.Controls.Add(interfaceCombo);

            var refreshButton = Button("Actualiser", 100);
            refreshButton.Click += delegate { RefreshInterfaces(); };
            topPanel.Controls.Add(refreshButton);

            applyButton.Text = "Appliquer";
            applyButton.Width = 110;
            applyButton.Height = 30;
            StyleButton(applyButton, true, false);
            applyButton.Click += delegate { ApplyFields(); };
            topPanel.Controls.Add(applyButton);

            newProfileButton.Text = "Nouveau profil";
            newProfileButton.Width = 125;
            newProfileButton.Height = 30;
            StyleButton(newProfileButton, false, false);
            newProfileButton.Click += delegate { NewProfile(); };
            topPanel.Controls.Add(newProfileButton);

            saveButton.Text = "Sauver profil";
            saveButton.Width = 115;
            saveButton.Height = 30;
            StyleButton(saveButton, false, false);
            saveButton.Click += delegate { SaveCurrentAsProfile(); };
            topPanel.Controls.Add(saveButton);

            copyCurrentButton.Text = "Copier config";
            copyCurrentButton.Width = 115;
            copyCurrentButton.Height = 30;
            StyleButton(copyCurrentButton, false, false);
            copyCurrentButton.Click += delegate { CopyCurrentConfigurationToProfile(); };
            topPanel.Controls.Add(copyCurrentButton);

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, BackColor = AppBackground, Margin = new Padding(0, 0, 10, 0) };
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            root.Controls.Add(left, 0, 1);

            var currentGroup = Group("Configuration courante");
            var currentPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, BackColor = Surface };
            currentPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            currentPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            currentGroup.Controls.Add(currentPanel);

            var identityPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Padding = new Padding(0, 0, 0, 8), BackColor = Surface };
            identityPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
            identityPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
            identityPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
            ConfigureIdentityLabel(currentInterfaceNameLabel, "Interface");
            ConfigureIdentityLabel(currentInterfaceDescriptionLabel, "Description");
            ConfigureIdentityLabel(currentInterfaceStatusLabel, "Etat");
            identityPanel.Controls.Add(currentInterfaceNameLabel, 0, 0);
            identityPanel.Controls.Add(currentInterfaceDescriptionLabel, 1, 0);
            identityPanel.Controls.Add(currentInterfaceStatusLabel, 2, 0);
            currentPanel.Controls.Add(identityPanel, 0, 0);

            ConfigureCurrentConfigGrid();
            currentPanel.Controls.Add(currentConfigGrid, 0, 1);
            left.Controls.Add(currentGroup, 0, 0);

            var editGroup = Group("Paramètres a appliquer");
            editGroup.MinimumSize = new Size(0, 270);
            var editGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12, 8, 12, 8), AutoSize = false, BackColor = Surface };
            editGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
            editGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            editGroup.Controls.Add(editGrid);
            left.Controls.Add(editGroup, 0, 1);

            AddField(editGrid, "Nom profil", profileNameText);
            dhcpCheck.Text = "Utiliser DHCP pour IP et DNS";
            dhcpCheck.AutoSize = true;
            dhcpCheck.CheckedChanged += delegate { ToggleStaticFields(); };
            editGrid.Controls.Add(new Label());
            editGrid.Controls.Add(dhcpCheck);
            AddField(editGrid, "Adresse IP", ipText);
            AddField(editGrid, "Masque", maskText);
            AddField(editGrid, "CIDR", cidrText);
            AddField(editGrid, "Passerelle", gatewayText);
            AddField(editGrid, "DNS primaire", primaryDnsText);
            AddField(editGrid, "DNS secondaire", secondaryDnsText);
            maskText.TextChanged += delegate { SyncCidrFromMask(); };
            cidrText.TextChanged += delegate { SyncMaskFromCidr(); };

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, BackColor = AppBackground, Margin = new Padding(10, 0, 0, 0) };
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
            root.Controls.Add(right, 1, 1);

            var profilesGroup = Group("Profils");
            profilesList.Dock = DockStyle.Fill;
            profilesList.BorderStyle = BorderStyle.FixedSingle;
            profilesList.BackColor = Color.FromArgb(249, 250, 252);
            profilesList.ForeColor = TextColor;
            profilesList.Font = new Font("Segoe UI", 10F);
            profilesList.ItemHeight = 22;
            profilesList.SelectedIndexChanged += delegate { LoadSelectedProfileIntoFields(); };
            profilesGroup.Controls.Add(profilesList);
            right.Controls.Add(profilesGroup, 0, 0);

            var actionPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(0, 10, 0, 0),
                BackColor = AppBackground
            };
            actionPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            actionPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            actionPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            actionPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

            applyProfileButton.Text = "Appliquer profil";
            applyProfileButton.Dock = DockStyle.Fill;
            StyleButton(applyProfileButton, true, false);
            applyProfileButton.Click += delegate { ApplySelectedProfile(); };
            actionPanel.Controls.Add(applyProfileButton, 0, 0);

            deleteProfileButton.Text = "Supprimer profil";
            deleteProfileButton.Dock = DockStyle.Fill;
            StyleButton(deleteProfileButton, false, true);
            deleteProfileButton.Click += delegate { DeleteSelectedProfile(); };
            actionPanel.Controls.Add(deleteProfileButton, 1, 0);

            duplicateProfileButton.Text = "Dupliquer profil";
            duplicateProfileButton.Dock = DockStyle.Fill;
            StyleButton(duplicateProfileButton, false, false);
            duplicateProfileButton.Click += delegate { DuplicateSelectedProfile(); };
            actionPanel.Controls.Add(duplicateProfileButton, 0, 1);
            actionPanel.SetColumnSpan(duplicateProfileButton, 2);
            right.Controls.Add(actionPanel, 0, 1);

        }

        private void BuildMenu()
        {
            menuStrip.BackColor = Surface;
            menuStrip.ForeColor = TextColor;
            menuStrip.Font = new Font("Segoe UI", 9F);
            menuStrip.Dock = DockStyle.Top;

            var displayMenu = new ToolStripMenuItem("Affichage");
            systemThemeMenuItem.Click += delegate { SetThemeMode(ThemeMode.System); };
            lightThemeMenuItem.Click += delegate { SetThemeMode(ThemeMode.Light); };
            darkThemeMenuItem.Click += delegate { SetThemeMode(ThemeMode.Dark); };
            displayMenu.DropDownItems.Add(systemThemeMenuItem);
            displayMenu.DropDownItems.Add(lightThemeMenuItem);
            displayMenu.DropDownItems.Add(darkThemeMenuItem);

            var helpMenu = new ToolStripMenuItem("A propos");
            helpMenu.Click += delegate { ShowAboutDialog(); };
            menuStrip.Items.Add(displayMenu);
            menuStrip.Items.Add(helpMenu);
        }

        private void BuildStatusBar()
        {
            statusStrip.Dock = DockStyle.Bottom;
            statusStrip.BackColor = Color.FromArgb(238, 242, 247);
            statusStrip.ForeColor = MutedText;
            statusStrip.SizingGrip = false;
            statusStrip.Padding = new Padding(8, 0, 8, 0);
            statusStrip.Font = new Font("Segoe UI", 9F);

            statusLabel.Spring = true;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.ForeColor = MutedText;
            statusLabel.Text = "Pret.";

            statusStrip.Items.Add(statusLabel);
        }

        private void ShowAboutDialog()
        {
            MessageBox.Show(
                "ChangeIP" + Environment.NewLine +
                "Gestion rapide des configurations IPv4 Windows 10/11." + Environment.NewLine + Environment.NewLine +
                "Credits" + Environment.NewLine +
                "Developpement: Yannick DALENCON" + Environment.NewLine +
                "Technologies: C# WinForms, .NET Framework, netsh" + Environment.NewLine + Environment.NewLine +
                "@2026",
                "A propos de ChangeIP",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void SetThemeMode(ThemeMode mode)
        {
            currentThemeMode = mode;
            ApplyTheme();
            SetStatus("Theme applique: " + GetThemeLabel(mode) + ".");
        }

        private void SystemEvents_UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (currentThemeMode == ThemeMode.System)
            {
                ApplyTheme();
            }
        }

        private static string GetThemeLabel(ThemeMode mode)
        {
            if (mode == ThemeMode.Light) return "Clair";
            if (mode == ThemeMode.Dark) return "Sombre";
            return "Systeme";
        }

        private void ApplyTheme()
        {
            bool dark = currentThemeMode == ThemeMode.Dark || (currentThemeMode == ThemeMode.System && IsSystemDarkTheme());
            SetPalette(dark);
            ApplyThemeToControl(this);
            ApplyDataGridTheme();
            StyleKnownButtons();
            ApplyMenuTheme();
            ApplyStatusTheme();

            systemThemeMenuItem.Checked = currentThemeMode == ThemeMode.System;
            lightThemeMenuItem.Checked = currentThemeMode == ThemeMode.Light;
            darkThemeMenuItem.Checked = currentThemeMode == ThemeMode.Dark;
        }

        private static void SetPalette(bool dark)
        {
            if (dark)
            {
                AppBackground = Color.FromArgb(17, 24, 39);
                Surface = Color.FromArgb(31, 41, 55);
                InputBack = Color.FromArgb(17, 24, 39);
                HeaderBack = Color.FromArgb(55, 65, 81);
                Border = Color.FromArgb(75, 85, 99);
                Primary = Color.FromArgb(59, 130, 246);
                PrimaryDark = Color.FromArgb(37, 99, 235);
                TextColor = Color.FromArgb(243, 244, 246);
                MutedText = Color.FromArgb(209, 213, 219);
                Danger = Color.FromArgb(252, 165, 165);
                DangerBorder = Color.FromArgb(127, 29, 29);
                SelectionBack = Color.FromArgb(30, 64, 175);
                StatusBack = Color.FromArgb(31, 41, 55);
            }
            else
            {
                AppBackground = Color.FromArgb(245, 247, 250);
                Surface = Color.White;
                InputBack = Color.FromArgb(249, 250, 252);
                HeaderBack = Color.FromArgb(238, 242, 247);
                Border = Color.FromArgb(215, 221, 230);
                Primary = Color.FromArgb(37, 99, 235);
                PrimaryDark = Color.FromArgb(29, 78, 216);
                TextColor = Color.FromArgb(24, 31, 42);
                MutedText = Color.FromArgb(90, 100, 115);
                Danger = Color.FromArgb(185, 28, 28);
                DangerBorder = Color.FromArgb(248, 180, 180);
                SelectionBack = Color.FromArgb(219, 234, 254);
                StatusBack = Color.FromArgb(238, 242, 247);
            }
        }

        private static bool IsSystemDarkTheme()
        {
            try
            {
                object value = Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme",
                    1);
                return value is int && (int)value == 0;
            }
            catch
            {
                return false;
            }
        }

        private void ApplyThemeToControl(Control control)
        {
            if (control == this)
            {
                control.BackColor = AppBackground;
                control.ForeColor = TextColor;
            }
            else if (control is GroupBox)
            {
                control.BackColor = Surface;
                control.ForeColor = TextColor;
            }
            else if (control is TextBox)
            {
                control.BackColor = InputBack;
                control.ForeColor = TextColor;
            }
            else if (control is ComboBox)
            {
                control.BackColor = InputBack;
                control.ForeColor = TextColor;
            }
            else if (control is ListBox)
            {
                control.BackColor = InputBack;
                control.ForeColor = TextColor;
            }
            else if (control is Label)
            {
                control.ForeColor = MutedText;
                if (control.Name == "AppTitleLabel")
                {
                    control.ForeColor = TextColor;
                }
                if (control == currentInterfaceNameLabel || control == currentInterfaceDescriptionLabel || control == currentInterfaceStatusLabel)
                {
                    control.BackColor = InputBack;
                    control.ForeColor = TextColor;
                }
            }
            else if (control is TableLayoutPanel || control is FlowLayoutPanel || control is Panel)
            {
                control.BackColor = IsInsideGroupBox(control) ? Surface : AppBackground;
                control.ForeColor = TextColor;
            }

            foreach (Control child in control.Controls)
            {
                ApplyThemeToControl(child);
            }
        }

        private static bool IsInsideGroupBox(Control control)
        {
            Control parent = control.Parent;
            while (parent != null)
            {
                if (parent is GroupBox)
                {
                    return true;
                }
                parent = parent.Parent;
            }
            return false;
        }

        private void ApplyDataGridTheme()
        {
            currentConfigGrid.BackgroundColor = InputBack;
            currentConfigGrid.GridColor = Border;
            currentConfigGrid.DefaultCellStyle.BackColor = InputBack;
            currentConfigGrid.DefaultCellStyle.ForeColor = TextColor;
            currentConfigGrid.DefaultCellStyle.SelectionBackColor = SelectionBack;
            currentConfigGrid.DefaultCellStyle.SelectionForeColor = TextColor;
            currentConfigGrid.ColumnHeadersDefaultCellStyle.BackColor = HeaderBack;
            currentConfigGrid.ColumnHeadersDefaultCellStyle.ForeColor = TextColor;
            currentConfigGrid.Columns[0].DefaultCellStyle.ForeColor = MutedText;
        }

        private void StyleKnownButtons()
        {
            StyleButton(applyButton, true, false);
            StyleButton(applyProfileButton, true, false);
            StyleButton(deleteProfileButton, false, true);
            StyleButton(newProfileButton, false, false);
            StyleButton(saveButton, false, false);
            StyleButton(copyCurrentButton, false, false);
            StyleButton(duplicateProfileButton, false, false);
        }

        private void ApplyMenuTheme()
        {
            menuStrip.BackColor = Surface;
            menuStrip.ForeColor = TextColor;
            foreach (ToolStripMenuItem item in menuStrip.Items)
            {
                ApplyMenuItemTheme(item);
            }
        }

        private void ApplyMenuItemTheme(ToolStripMenuItem item)
        {
            item.BackColor = Surface;
            item.ForeColor = TextColor;
            foreach (ToolStripItem child in item.DropDownItems)
            {
                child.BackColor = Surface;
                child.ForeColor = TextColor;
                ToolStripMenuItem childMenu = child as ToolStripMenuItem;
                if (childMenu != null)
                {
                    ApplyMenuItemTheme(childMenu);
                }
            }
        }

        private void ApplyStatusTheme()
        {
            statusStrip.BackColor = StatusBack;
            statusStrip.ForeColor = MutedText;
            statusLabel.ForeColor = MutedText;
        }

        private static GroupBox Group(string title)
        {
            return new GroupBox
            {
                Text = title,
                Dock = DockStyle.Fill,
                Padding = new Padding(12),
                BackColor = Surface,
                ForeColor = TextColor,
                Font = new Font("Segoe UI Semibold", 9.5F),
                Margin = new Padding(0, 0, 0, 12)
            };
        }

        private static Button Button(string text, int width)
        {
            var button = new Button { Text = text, Width = width, Height = 30 };
            StyleButton(button, false, false);
            return button;
        }

        private static void AddField(TableLayoutPanel grid, string label, Control input)
        {
            input.Dock = DockStyle.Fill;
            input.Margin = new Padding(0, 2, 0, 2);
            input.Font = new Font("Segoe UI", 9.5F);
            if (input is TextBox)
            {
                var textBox = (TextBox)input;
                textBox.BorderStyle = BorderStyle.FixedSingle;
                textBox.BackColor = Color.FromArgb(249, 250, 252);
                textBox.ForeColor = TextColor;
            }
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(new Label
            {
                Text = label,
                AutoSize = true,
                Padding = new Padding(0, 5, 8, 0),
                ForeColor = MutedText,
                Font = new Font("Segoe UI", 9.2F)
            });
            grid.Controls.Add(input);
        }

        private static void StyleButton(Button button, bool primary, bool danger)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = danger ? DangerBorder : Border;
            button.BackColor = primary ? Primary : Surface;
            button.ForeColor = primary ? Color.White : (danger ? Danger : TextColor);
            button.Font = new Font("Segoe UI Semibold", 9F);
            button.Margin = new Padding(4, 1, 4, 1);
            button.UseVisualStyleBackColor = false;
            button.Cursor = Cursors.Hand;
        }

        private void ConfigureCurrentConfigGrid()
        {
            currentConfigGrid.Dock = DockStyle.Fill;
            currentConfigGrid.MinimumSize = new Size(0, 120);
            currentConfigGrid.BackgroundColor = Color.FromArgb(249, 250, 252);
            currentConfigGrid.BorderStyle = BorderStyle.FixedSingle;
            currentConfigGrid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            currentConfigGrid.GridColor = Border;
            currentConfigGrid.RowHeadersVisible = false;
            currentConfigGrid.ColumnHeadersVisible = false;
            currentConfigGrid.AllowUserToAddRows = false;
            currentConfigGrid.AllowUserToDeleteRows = false;
            currentConfigGrid.AllowUserToResizeRows = false;
            currentConfigGrid.AllowUserToResizeColumns = true;
            currentConfigGrid.ReadOnly = true;
            currentConfigGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            currentConfigGrid.MultiSelect = false;
            currentConfigGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            currentConfigGrid.DefaultCellStyle.BackColor = Color.FromArgb(249, 250, 252);
            currentConfigGrid.DefaultCellStyle.ForeColor = TextColor;
            currentConfigGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            currentConfigGrid.DefaultCellStyle.SelectionForeColor = TextColor;
            currentConfigGrid.DefaultCellStyle.Font = new Font("Segoe UI", 9.2F);

            currentConfigGrid.Columns.Clear();
            currentConfigGrid.Columns.Add("Property", "Parametre");
            currentConfigGrid.Columns.Add("Configured", "Configure");
            currentConfigGrid.Columns.Add("Active", "Utilise par le systeme");
            currentConfigGrid.ColumnHeadersVisible = true;
            currentConfigGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(238, 242, 247);
            currentConfigGrid.ColumnHeadersDefaultCellStyle.ForeColor = TextColor;
            currentConfigGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9F);
            currentConfigGrid.EnableHeadersVisualStyles = false;
            currentConfigGrid.Columns[0].Width = 120;
            currentConfigGrid.Columns[0].DefaultCellStyle.ForeColor = MutedText;
            currentConfigGrid.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            currentConfigGrid.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            currentConfigGrid.Rows.Clear();
        }

        private static void ConfigureIdentityLabel(Label label, string title)
        {
            label.Dock = DockStyle.Fill;
            label.AutoEllipsis = true;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.BackColor = Color.FromArgb(249, 250, 252);
            label.ForeColor = TextColor;
            label.Font = new Font("Segoe UI", 9.2F);
            label.Padding = new Padding(10, 4, 8, 4);
            label.Margin = new Padding(0, 0, 8, 0);
            label.Text = title + ":";
        }

        private void SetCurrentInterfaceHeader(string name, string description, string status)
        {
            currentInterfaceNameLabel.Text = "Interface: " + (name ?? "");
            currentInterfaceDescriptionLabel.Text = "Description: " + (description ?? "");
            currentInterfaceStatusLabel.Text = "Etat: " + (status ?? "");
        }

        private void SetCurrentConfigRows(params string[] values)
        {
            currentConfigGrid.Rows.Clear();
            for (int i = 0; i + 2 < values.Length; i += 3)
            {
                currentConfigGrid.Rows.Add(values[i], values[i + 1], values[i + 2]);
            }
            currentConfigGrid.ClearSelection();
        }

        private void ToggleStaticFields()
        {
            bool enabled = !dhcpCheck.Checked;
            ipText.Enabled = enabled;
            maskText.Enabled = enabled;
            cidrText.Enabled = enabled;
            gatewayText.Enabled = enabled;
            primaryDnsText.Enabled = enabled;
            secondaryDnsText.Enabled = enabled;
        }

        private void RefreshInterfaces()
        {
            try
            {
                SetStatus("Lecture des interfaces reseau...");
                interfaceCombo.Items.Clear();
                networkInterfaces = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .OrderByDescending(n => n.OperationalStatus == OperationalStatus.Up)
                    .ThenBy(n => n.Name)
                    .ToList();

                foreach (NetworkInterface adapter in networkInterfaces)
                {
                    interfaceCombo.Items.Add(adapter.Name);
                }

                if (interfaceCombo.Items.Count > 0)
                {
                    interfaceCombo.SelectedIndex = 0;
                    RefreshCurrentConfiguration();
                }
                else
                {
                    SetCurrentInterfaceHeader("", "", "");
                    SetCurrentConfigRows("Info", "Aucune interface reseau detectee.", "");
                }
                SetStatus("Interfaces chargees.");
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private void WarnIfNotAdministrator()
        {
            if (!IsAdministrator())
            {
                SetStatus("Attention: lancez l'application en administrateur pour modifier la configuration reseau.");
            }
        }

        private static bool IsAdministrator()
        {
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        private void RefreshCurrentConfiguration()
        {
            if (interfaceCombo.SelectedItem == null)
            {
                return;
            }

            try
            {
                string alias = interfaceCombo.SelectedItem.ToString();
                NetworkInterface adapter = FindAdapter(alias);
                if (adapter == null)
                {
                    SetCurrentInterfaceHeader("", "", "");
                    SetCurrentConfigRows("Info", "Interface introuvable.", "");
                    return;
                }

                NetworkConfigSnapshot config = GetConfiguredNetworkConfig(adapter);
                string mask = config.ConfiguredSubnetMask ?? "";
                string cidr = mask.Length == 0 ? "" : MaskToPrefix(mask).ToString();
                string activeMask = config.ActiveSubnetMask ?? "";
                string activeCidr = activeMask.Length == 0 ? "" : MaskToPrefix(activeMask).ToString();
                string[] configuredDns = SplitDns(config.DnsServers);
                string[] activeDns = SplitDns(config.ActiveDnsServers);

                SetCurrentInterfaceHeader(config.InterfaceName, config.Description, config.Status);
                SetCurrentConfigRows(
                    "Adresse IPv4", config.ConfiguredIPAddress, config.ActiveIPAddress,
                    "Masque", mask, activeMask,
                    "CIDR", cidr.Length == 0 ? "" : "/" + cidr, activeCidr.Length == 0 ? "" : "/" + activeCidr,
                    "Passerelle", config.Gateway, "",
                    "DNS primaire", configuredDns.Length > 0 ? configuredDns[0] : "", activeDns.Length > 0 ? activeDns[0] : "",
                    "DNS secondaire", configuredDns.Length > 1 ? configuredDns[1] : "", activeDns.Length > 1 ? activeDns[1] : "",
                    "DHCP active", config.DhcpEnabled ? "oui" : "non", "");
            }
            catch (Exception ex)
            {
                SetCurrentInterfaceHeader("", "", "");
                SetCurrentConfigRows("Erreur", ex.Message, "");
            }
        }

        private void RefreshCurrentConfigurationAfterApply(string appliedInterfaceName)
        {
            string selectedInterface = interfaceCombo.SelectedItem == null ? appliedInterfaceName : interfaceCombo.SelectedItem.ToString();
            Application.DoEvents();
            Thread.Sleep(700);

            networkInterfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .OrderByDescending(n => n.OperationalStatus == OperationalStatus.Up)
                .ThenBy(n => n.Name)
                .ToList();

            SelectInterface(selectedInterface);
            RefreshCurrentConfiguration();
        }

        private void FillFieldsFromCurrentConfiguration()
        {
            if (interfaceCombo.SelectedItem == null)
            {
                return;
            }

            try
            {
                string alias = interfaceCombo.SelectedItem.ToString();
                NetworkInterface adapter = FindAdapter(alias);
                if (adapter == null)
                {
                    return;
                }

                NetworkConfigSnapshot config = GetConfiguredNetworkConfig(adapter);
                ipText.Text = config.ConfiguredIPAddress;
                SetSubnetFields(config.ConfiguredSubnetMask);
                gatewayText.Text = config.Gateway;
                SetDnsFields(config.DnsServers);
                dhcpCheck.Checked = config.DhcpEnabled;
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private void CopyCurrentConfigurationToProfile()
        {
            try
            {
                FillFieldsFromCurrentConfiguration();
                string currentName = profileNameText.Text.Trim();
                if (currentName.Length == 0)
                {
                    string adapterName = interfaceCombo.SelectedItem == null ? "Interface" : interfaceCombo.SelectedItem.ToString();
                    currentName = adapterName + " - " + DateTime.Now.ToString("yyyy-MM-dd HH-mm");
                }

                string name = PromptForProfileName(currentName);
                if (string.IsNullOrWhiteSpace(name))
                {
                    SetStatus("Copie annulee.");
                    return;
                }

                profileNameText.Text = name.Trim();
                SaveCurrentAsProfile();
                SetStatus("Configuration courante copiee dans le profil.");
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private void DuplicateSelectedProfile()
        {
            try
            {
                NetworkProfile selected = profilesList.SelectedItem as NetworkProfile;
                if (selected == null)
                {
                    MessageBox.Show("Selectionnez un profil a dupliquer.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string name = PromptForProfileName(GetDuplicateProfileName(selected.Name));
                if (string.IsNullOrWhiteSpace(name))
                {
                    SetStatus("Duplication annulee.");
                    return;
                }

                name = name.Trim();
                NetworkProfile existing = profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
                if (existing != null && MessageBox.Show("Un profil porte deja ce nom. Le remplacer ?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    SetStatus("Duplication annulee.");
                    return;
                }

                var duplicate = new NetworkProfile
                {
                    Name = name,
                    InterfaceAlias = selected.InterfaceAlias,
                    UseDhcp = selected.UseDhcp,
                    IPAddress = selected.IPAddress,
                    SubnetMask = selected.SubnetMask,
                    Gateway = selected.Gateway,
                    DnsServers = selected.DnsServers
                };

                if (existing != null)
                {
                    profiles.Remove(existing);
                }

                profiles.Add(duplicate);
                SaveProfiles();
                RefreshProfilesList();
                SelectProfileByName(duplicate.Name);
                SetStatus("Profil duplique.");
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private string GetDuplicateProfileName(string sourceName)
        {
            string baseName = string.IsNullOrWhiteSpace(sourceName) ? "Profil" : sourceName.Trim();
            string candidate = baseName + " - copie";
            int index = 2;

            while (profiles.Any(p => string.Equals(p.Name, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                candidate = baseName + " - copie " + index;
                index++;
            }

            return candidate;
        }

        private string PromptForProfileName(string defaultName)
        {
            using (var dialog = new Form())
            using (var nameBox = new TextBox())
            using (var okButton = new Button())
            using (var cancelButton = new Button())
            using (var label = new Label())
            {
                dialog.Text = "Nom du profil";
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.MinimizeBox = false;
                dialog.MaximizeBox = false;
                dialog.ClientSize = new Size(420, 130);
                dialog.Font = Font;

                label.Text = "Nom du profil";
                label.AutoSize = true;
                label.Location = new Point(14, 18);
                dialog.Controls.Add(label);

                nameBox.Text = defaultName ?? "";
                nameBox.Location = new Point(14, 45);
                nameBox.Width = 390;
                dialog.Controls.Add(nameBox);

                okButton.Text = "OK";
                okButton.DialogResult = DialogResult.OK;
                okButton.Location = new Point(238, 88);
                okButton.Width = 80;
                dialog.Controls.Add(okButton);

                cancelButton.Text = "Annuler";
                cancelButton.DialogResult = DialogResult.Cancel;
                cancelButton.Location = new Point(324, 88);
                cancelButton.Width = 80;
                dialog.Controls.Add(cancelButton);

                dialog.AcceptButton = okButton;
                dialog.CancelButton = cancelButton;

                nameBox.SelectAll();
                return dialog.ShowDialog(this) == DialogResult.OK ? nameBox.Text : null;
            }
        }

        private void ApplyFields()
        {
            var profile = ReadProfileFromFields();
            ApplyProfile(profile);
        }

        private void ApplySelectedProfile()
        {
            NetworkProfile selected = profilesList.SelectedItem as NetworkProfile;
            if (selected == null)
            {
                MessageBox.Show("Selectionnez un profil.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ApplyProfile(selected);
        }

        private void NewProfile()
        {
            profilesList.ClearSelected();
            profileNameText.Clear();
            dhcpCheck.Checked = false;
            ipText.Clear();
            SetSubnetFields("");
            gatewayText.Clear();
            primaryDnsText.Clear();
            secondaryDnsText.Clear();
            profileNameText.Focus();
            SetStatus("Nouveau profil pret a etre renseigne.");
        }

        private void ApplyProfile(NetworkProfile profile)
        {
            try
            {
                ValidateProfile(profile);
                NetworkInterface targetAdapter = FindAdapter(profile.InterfaceAlias);
                if (targetAdapter == null)
                {
                    throw new InvalidOperationException("Interface reseau introuvable: " + profile.InterfaceAlias);
                }

                if (profile.UseDhcp)
                {
                    SetStatus("Application de la configuration DHCP...");
                    SetDhcpConfiguration(targetAdapter);
                }
                else
                {
                    string[] dnsServers = SplitDns(profile.DnsServers);
                    SetStatus("Application de la configuration statique...");
                    SetStaticConfiguration(targetAdapter, profile, dnsServers);
                }

                RefreshCurrentConfigurationAfterApply(profile.InterfaceAlias);
                SetStatus("Configuration appliquee.");
                MessageBox.Show("Configuration appliquee avec succes.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private void SaveCurrentAsProfile()
        {
            try
            {
                NetworkProfile profile = ReadProfileFromFields();
                ValidateProfile(profile);
                int existing = profiles.FindIndex(p => string.Equals(p.Name, profile.Name, StringComparison.OrdinalIgnoreCase));
                if (existing >= 0)
                {
                    profiles[existing] = profile;
                }
                else
                {
                    profiles.Add(profile);
                }
                SaveProfiles();
                RefreshProfilesList();
                SelectProfileByName(profile.Name);
                SetStatus("Profil enregistre.");
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        private void DeleteSelectedProfile()
        {
            NetworkProfile selected = profilesList.SelectedItem as NetworkProfile;
            if (selected == null)
            {
                return;
            }
            if (MessageBox.Show("Supprimer le profil \"" + selected.Name + "\" ?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                profiles.Remove(selected);
                SaveProfiles();
                RefreshProfilesList();
            }
        }

        private NetworkProfile ReadProfileFromFields()
        {
            return new NetworkProfile
            {
                Name = profileNameText.Text.Trim(),
                InterfaceAlias = interfaceCombo.SelectedItem == null ? "" : interfaceCombo.SelectedItem.ToString(),
                UseDhcp = dhcpCheck.Checked,
                IPAddress = ipText.Text.Trim(),
                SubnetMask = ReadSubnetInput(),
                Gateway = gatewayText.Text.Trim(),
                DnsServers = ReadDnsInput()
            };
        }

        private string ReadSubnetInput()
        {
            string mask = maskText.Text.Trim();
            string cidr = cidrText.Text.Trim();

            if (lastSubnetInput == "cidr" && cidr.Length > 0)
            {
                return cidr;
            }
            if (mask.Length > 0)
            {
                return mask;
            }
            return cidr;
        }

        private string ReadDnsInput()
        {
            var values = new List<string>();
            if (!string.IsNullOrWhiteSpace(primaryDnsText.Text))
            {
                values.Add(primaryDnsText.Text.Trim());
            }
            if (!string.IsNullOrWhiteSpace(secondaryDnsText.Text))
            {
                values.Add(secondaryDnsText.Text.Trim());
            }
            return string.Join(",", values.ToArray());
        }

        private void SetDnsFields(string dns)
        {
            string[] servers = SplitDns(dns);
            primaryDnsText.Text = servers.Length > 0 ? servers[0] : "";
            secondaryDnsText.Text = servers.Length > 1 ? servers[1] : "";
        }

        private void SetSubnetFields(string value)
        {
            syncingSubnetFields = true;
            try
            {
                string text = (value ?? "").Trim();
                if (text.Length == 0)
                {
                    maskText.Clear();
                    cidrText.Clear();
                    return;
                }

                string normalized = NormalizeSubnetMask(text);
                maskText.Text = normalized;
                cidrText.Text = MaskToPrefix(normalized).ToString();
                lastSubnetInput = text.StartsWith("/", StringComparison.Ordinal) || IsInteger(text) ? "cidr" : "mask";
            }
            catch
            {
                maskText.Text = value ?? "";
                cidrText.Clear();
            }
            finally
            {
                syncingSubnetFields = false;
            }
        }

        private void SyncCidrFromMask()
        {
            if (syncingSubnetFields)
            {
                return;
            }

            lastSubnetInput = "mask";
            string mask = maskText.Text.Trim();
            syncingSubnetFields = true;
            try
            {
                if (mask.Length == 0)
                {
                    cidrText.Clear();
                    return;
                }
                if (!IsInteger(mask.TrimStart('/')))
                {
                    cidrText.Text = MaskToPrefix(mask).ToString();
                }
            }
            catch
            {
            }
            finally
            {
                syncingSubnetFields = false;
            }
        }

        private void SyncMaskFromCidr()
        {
            if (syncingSubnetFields)
            {
                return;
            }

            lastSubnetInput = "cidr";
            string cidr = cidrText.Text.Trim();
            syncingSubnetFields = true;
            try
            {
                if (cidr.Length == 0)
                {
                    return;
                }
                maskText.Text = NormalizeSubnetMask(cidr);
            }
            catch
            {
            }
            finally
            {
                syncingSubnetFields = false;
            }
        }

        private static void ValidateProfile(NetworkProfile profile)
        {
            if (string.IsNullOrWhiteSpace(profile.Name))
            {
                throw new InvalidOperationException("Le nom du profil est obligatoire.");
            }
            if (string.IsNullOrWhiteSpace(profile.InterfaceAlias))
            {
                throw new InvalidOperationException("Selectionnez une interface reseau.");
            }
            if (!profile.UseDhcp)
            {
                ValidateIp(profile.IPAddress, "adresse IP");
                NormalizeSubnetMask(profile.SubnetMask);
                if (!string.IsNullOrWhiteSpace(profile.Gateway))
                {
                    ValidateIp(profile.Gateway, "passerelle");
                }
                foreach (string dns in SplitDns(profile.DnsServers))
                {
                    ValidateIp(dns, "DNS");
                }
            }
        }

        private static void ValidateIp(string value, string label)
        {
            IPAddress parsed;
            if (string.IsNullOrWhiteSpace(value) || !IPAddress.TryParse(value, out parsed))
            {
                throw new InvalidOperationException("La valeur " + label + " est invalide.");
            }
        }

        private void LoadSelectedProfileIntoFields()
        {
            NetworkProfile selected = profilesList.SelectedItem as NetworkProfile;
            if (selected == null)
            {
                return;
            }

            profileNameText.Text = selected.Name;
            dhcpCheck.Checked = selected.UseDhcp;
            ipText.Text = selected.IPAddress;
            SetSubnetFields(selected.SubnetMask);
            gatewayText.Text = selected.Gateway;
            SetDnsFields(selected.DnsServers);
        }

        private void SelectInterface(string alias)
        {
            for (int i = 0; i < interfaceCombo.Items.Count; i++)
            {
                if (string.Equals(interfaceCombo.Items[i].ToString(), alias, StringComparison.OrdinalIgnoreCase))
                {
                    interfaceCombo.SelectedIndex = i;
                    return;
                }
            }
        }

        private void SelectProfileByName(string name)
        {
            for (int i = 0; i < profilesList.Items.Count; i++)
            {
                NetworkProfile profile = profilesList.Items[i] as NetworkProfile;
                if (profile != null && string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    profilesList.SelectedIndex = i;
                    return;
                }
            }
        }

        private NetworkInterface FindAdapter(string alias)
        {
            NetworkInterface fresh = NetworkInterface.GetAllNetworkInterfaces()
                .FirstOrDefault(n => string.Equals(n.Name, alias, StringComparison.OrdinalIgnoreCase));
            if (fresh != null)
            {
                return fresh;
            }

            return networkInterfaces.FirstOrDefault(n => string.Equals(n.Name, alias, StringComparison.OrdinalIgnoreCase));
        }

        private static ManagementObject GetWmiAdapterConfiguration(NetworkInterface adapter)
        {
            ManagementObject bySettingId = FindWmiAdapterConfigurationByQuery(
                "SELECT * FROM Win32_NetworkAdapterConfiguration WHERE SettingID = '" + WmiQuote(adapter.Id) + "'");
            if (bySettingId != null)
            {
                return bySettingId;
            }

            ManagementObject byNetConnectionId = FindWmiAdapterConfigurationByNetConnectionId(adapter.Name);
            if (byNetConnectionId != null)
            {
                return byNetConnectionId;
            }

            ManagementObject byDescription = FindWmiAdapterConfigurationByQuery(
                "SELECT * FROM Win32_NetworkAdapterConfiguration WHERE Description = '" + WmiQuote(adapter.Description) + "'");
            if (byDescription != null)
            {
                return byDescription;
            }

            if (!string.IsNullOrWhiteSpace(adapter.GetPhysicalAddress().ToString()))
            {
                string mac = FormatMacAddress(adapter.GetPhysicalAddress().ToString());
                ManagementObject byMac = FindWmiAdapterConfigurationByQuery(
                    "SELECT * FROM Win32_NetworkAdapterConfiguration WHERE MACAddress = '" + WmiQuote(mac) + "'");
                if (byMac != null)
                {
                    return byMac;
                }
            }

            throw new InvalidOperationException("Configuration Windows introuvable pour l'interface " + adapter.Name + ".");
        }

        private static ManagementObject FindWmiAdapterConfigurationByNetConnectionId(string interfaceName)
        {
            string query = "SELECT * FROM Win32_NetworkAdapter WHERE NetConnectionID = '" + WmiQuote(interfaceName) + "'";
            using (var adapterSearcher = new ManagementObjectSearcher(query))
            {
                foreach (ManagementObject wmiAdapter in adapterSearcher.Get())
                {
                    object index = wmiAdapter["Index"];
                    if (index == null)
                    {
                        continue;
                    }

                    ManagementObject config = FindWmiAdapterConfigurationByQuery(
                        "SELECT * FROM Win32_NetworkAdapterConfiguration WHERE Index = " + index);
                    if (config != null)
                    {
                        return config;
                    }
                }
            }
            return null;
        }

        private static ManagementObject FindWmiAdapterConfigurationByQuery(string query)
        {
            using (var searcher = new ManagementObjectSearcher(query))
            {
                foreach (ManagementObject item in searcher.Get())
                {
                    return item;
                }
            }
            return null;
        }

        private static string WmiQuote(string value)
        {
            return (value ?? "").Replace("\\", "\\\\").Replace("'", "\\'");
        }

        private static string FormatMacAddress(string compact)
        {
            if (string.IsNullOrWhiteSpace(compact) || compact.Length < 12)
            {
                return compact;
            }

            var parts = new List<string>();
            for (int i = 0; i + 1 < compact.Length; i += 2)
            {
                parts.Add(compact.Substring(i, 2));
            }
            return string.Join(":", parts.ToArray()).ToUpperInvariant();
        }

        private static NetworkConfigSnapshot GetConfiguredNetworkConfig(NetworkInterface adapter)
        {
            try
            {
                using (ManagementObject config = GetWmiAdapterConfiguration(adapter))
                {
                    string[] ips = config["IPAddress"] as string[];
                    string[] masks = config["IPSubnet"] as string[];
                    string[] gateways = config["DefaultIPGateway"] as string[];
                    string[] dns = config["DNSServerSearchOrder"] as string[];

                    string ipv4 = FirstIpv4(ips);
                    int ipv4Index = IndexOf(ips, ipv4);
                    string mask = ipv4Index >= 0 && masks != null && ipv4Index < masks.Length ? masks[ipv4Index] : "";
                    NetworkConfigSnapshot live = GetLiveNetworkConfig(adapter);

                    return new NetworkConfigSnapshot
                    {
                        InterfaceName = adapter.Name,
                        Description = adapter.Description,
                        Status = adapter.OperationalStatus.ToString(),
                        DhcpEnabled = config["DHCPEnabled"] is bool && (bool)config["DHCPEnabled"],
                        ConfiguredIPAddress = ipv4,
                        ConfiguredSubnetMask = mask,
                        ActiveIPAddress = live.ActiveIPAddress,
                        ActiveSubnetMask = live.ActiveSubnetMask,
                        Gateway = FirstIpv4(gateways),
                        DnsServers = JoinIpv4(dns),
                        ActiveDnsServers = live.ActiveDnsServers
                    };
                }
            }
            catch
            {
                return GetLiveNetworkConfig(adapter);
            }
        }

        private static NetworkConfigSnapshot GetLiveNetworkConfig(NetworkInterface adapter)
        {
            IPInterfaceProperties props = adapter.GetIPProperties();
            UnicastIPAddressInformation ip = props.UnicastAddresses
                .Cast<UnicastIPAddressInformation>()
                .FirstOrDefault(x => x.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
            GatewayIPAddressInformation gateway = props.GatewayAddresses
                .Cast<GatewayIPAddressInformation>()
                .FirstOrDefault(x => x.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
            string dns = string.Join(",", props.DnsAddresses
                .Cast<IPAddress>()
                .Where(x => x.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                .Select(x => x.ToString()).ToArray());

            return new NetworkConfigSnapshot
            {
                InterfaceName = adapter.Name,
                Description = adapter.Description,
                Status = adapter.OperationalStatus.ToString(),
                DhcpEnabled = props.DhcpServerAddresses.Cast<IPAddress>().Any(x => x.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork),
                ConfiguredIPAddress = ip == null ? "" : ip.Address.ToString(),
                ConfiguredSubnetMask = ip == null || ip.IPv4Mask == null ? "" : ip.IPv4Mask.ToString(),
                ActiveIPAddress = ip == null ? "" : ip.Address.ToString(),
                ActiveSubnetMask = ip == null || ip.IPv4Mask == null ? "" : ip.IPv4Mask.ToString(),
                Gateway = gateway == null ? "" : gateway.Address.ToString(),
                DnsServers = dns,
                ActiveDnsServers = dns
            };
        }

        private static void SetDhcpConfiguration(NetworkInterface adapter)
        {
            using (ManagementObject config = GetWmiAdapterConfiguration(adapter))
            {
                SetIpDhcp(adapter, config);
                SetDnsServers(adapter, config, new string[0]);
            }
        }

        private static void SetIpDhcp(NetworkInterface adapter, ManagementObject config)
        {
            try
            {
                InvokeWmiMethod(config, "EnableDHCP", null, true);
            }
            catch (InvalidOperationException)
            {
                RunNetsh("interface ipv4 set address name=" + QuoteArgument(adapter.Name) + " source=dhcp");
            }
        }

        private static void SetStaticConfiguration(NetworkInterface adapter, NetworkProfile profile, string[] dnsServers)
        {
            using (ManagementObject config = GetWmiAdapterConfiguration(adapter))
            {
                using (ManagementBaseObject parameters = config.GetMethodParameters("EnableStatic"))
                {
                    parameters["IPAddress"] = new[] { profile.IPAddress };
                    parameters["SubnetMask"] = new[] { NormalizeSubnetMask(profile.SubnetMask) };
                    InvokeWmiMethod(config, "EnableStatic", parameters, false);
                }

                if (string.IsNullOrWhiteSpace(profile.Gateway))
                {
                    using (ManagementBaseObject parameters = config.GetMethodParameters("SetGateways"))
                    {
                        parameters["DefaultIPGateway"] = null;
                        parameters["GatewayCostMetric"] = null;
                        InvokeWmiMethod(config, "SetGateways", parameters, true);
                    }
                }
                else
                {
                    using (ManagementBaseObject parameters = config.GetMethodParameters("SetGateways"))
                    {
                        parameters["DefaultIPGateway"] = new[] { profile.Gateway };
                        parameters["GatewayCostMetric"] = new[] { 1 };
                        InvokeWmiMethod(config, "SetGateways", parameters, false);
                    }
                }

                SetDnsServers(adapter, config, dnsServers);
            }
        }

        private static void SetDnsServers(NetworkInterface adapter, ManagementObject config, string[] dnsServers)
        {
            try
            {
                using (ManagementBaseObject parameters = config.GetMethodParameters("SetDNSServerSearchOrder"))
                {
                    parameters["DNSServerSearchOrder"] = dnsServers.Length == 0 ? null : dnsServers;
                    InvokeWmiMethod(config, "SetDNSServerSearchOrder", parameters, true);
                }
            }
            catch (InvalidOperationException)
            {
                SetDnsServersWithNetsh(adapter.Name, dnsServers);
            }
        }

        private static void SetDnsServersWithNetsh(string interfaceName, string[] dnsServers)
        {
            if (dnsServers.Length == 0)
            {
                RunNetsh("interface ipv4 set dnsservers name=" + QuoteArgument(interfaceName) + " source=dhcp");
                return;
            }

            RunNetsh("interface ipv4 set dnsservers name=" + QuoteArgument(interfaceName) +
                " source=static address=" + dnsServers[0] + " validate=no");
            for (int i = 1; i < dnsServers.Length; i++)
            {
                RunNetsh("interface ipv4 add dnsservers name=" + QuoteArgument(interfaceName) +
                    " address=" + dnsServers[i] + " index=" + (i + 1) + " validate=no");
            }
        }

        private static void InvokeWmiMethod(ManagementObject config, string method, ManagementBaseObject parameters, bool allowAlreadyApplied)
        {
            using (ManagementBaseObject result = config.InvokeMethod(method, parameters, null))
            {
                uint code = Convert.ToUInt32(result["ReturnValue"]);
                if (code == 0 || code == 1 || (allowAlreadyApplied && code == 64))
                {
                    return;
                }
                throw new InvalidOperationException("Erreur Windows lors de l'appel " + method + " (code " + code + ").");
            }
        }

        private static string FirstIpv4(string[] values)
        {
            if (values == null)
            {
                return "";
            }
            return values.FirstOrDefault(IsIpv4) ?? "";
        }

        private static string JoinIpv4(string[] values)
        {
            if (values == null)
            {
                return "";
            }
            return string.Join(",", values.Where(IsIpv4).ToArray());
        }

        private static int IndexOf(string[] values, string value)
        {
            if (values == null || string.IsNullOrWhiteSpace(value))
            {
                return -1;
            }
            for (int i = 0; i < values.Length; i++)
            {
                if (string.Equals(values[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private static bool IsIpv4(string value)
        {
            IPAddress parsed;
            return IPAddress.TryParse(value, out parsed) && parsed.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;
        }

        private void LoadProfiles()
        {
            try
            {
                if (File.Exists(profilesPath))
                {
                    string json = File.ReadAllText(profilesPath, Encoding.UTF8);
                    profiles = new JavaScriptSerializer().Deserialize<List<NetworkProfile>>(json) ?? new List<NetworkProfile>();
                }
            }
            catch
            {
                profiles = new List<NetworkProfile>();
            }
        }

        private void SaveProfiles()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(profilesPath));
            string json = new JavaScriptSerializer().Serialize(profiles);
            File.WriteAllText(profilesPath, json, Encoding.UTF8);
        }

        private void RefreshProfilesList()
        {
            profilesList.Items.Clear();
            foreach (NetworkProfile profile in profiles.OrderBy(p => p.Name))
            {
                profilesList.Items.Add(profile);
            }
            profilesList.DisplayMember = "Name";
        }

        private static string RunNetsh(string arguments)
        {
            return RunProcess("netsh.exe", arguments, true);
        }

        private static string RunProcess(string fileName, string arguments, bool allowBenignNetshMessages)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using (var process = Process.Start(psi))
            {
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    string message = string.IsNullOrWhiteSpace(error) ? output : error;
                    if (allowBenignNetshMessages && IsBenignNetshMessage(message))
                    {
                        return message.Trim();
                    }
                    throw new InvalidOperationException(message);
                }
                return output.Trim();
            }
        }

        private static bool IsBenignNetshMessage(string message)
        {
            string text = (message ?? "").ToLowerInvariant();
            return text.Contains("dhcp est deja active") ||
                   text.Contains("dhcp est déjà activé") ||
                   text.Contains("dhcp is already enabled");
        }

        private static string QuoteArgument(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";
        }

        private static string RunPowerShell(string command)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -EncodedCommand " + ToEncodedPowerShellCommand(command),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using (var process = Process.Start(psi))
            {
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? output : error);
                }
                return output.Trim();
            }
        }

        private static string ToEncodedPowerShellCommand(string command)
        {
            return Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
        }

        private static string PsQuote(string value)
        {
            return "'" + (value ?? "").Replace("'", "''") + "'";
        }

        private static string ToPowerShellStringArray(string[] values)
        {
            return "@(" + string.Join(",", values.Select(PsQuote).ToArray()) + ")";
        }

        private static string[] SplitDns(string dns)
        {
            return (dns ?? "")
                .Split(new[] { ',', ';', '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => x.Length > 0)
                .ToArray();
        }

        private static int MaskToPrefix(string mask)
        {
            string normalized = NormalizeSubnetMask(mask);
            IPAddress address;
            if (!IPAddress.TryParse(normalized, out address))
            {
                throw new InvalidOperationException("Le masque est invalide.");
            }

            byte[] bytes = address.GetAddressBytes();
            int prefix = 0;
            bool foundZero = false;
            foreach (byte b in bytes)
            {
                for (int bit = 7; bit >= 0; bit--)
                {
                    bool one = ((b >> bit) & 1) == 1;
                    if (one && foundZero)
                    {
                        throw new InvalidOperationException("Le masque doit etre contigu.");
                    }
                    if (one) prefix++;
                    else foundZero = true;
                }
            }
            return prefix;
        }

        private static string NormalizeSubnetMask(string value)
        {
            string text = (value ?? "").Trim();
            if (text.StartsWith("/", StringComparison.Ordinal))
            {
                text = text.Substring(1);
            }

            int prefix;
            if (int.TryParse(text, out prefix))
            {
                if (prefix < 0 || prefix > 32)
                {
                    throw new InvalidOperationException("Le CIDR doit etre compris entre 0 et 32.");
                }
                return PrefixToMask(prefix);
            }

            IPAddress address;
            if (!IPAddress.TryParse(text, out address))
            {
                throw new InvalidOperationException("Le masque est invalide. Exemples acceptes: 255.255.255.0, /24 ou 24.");
            }

            byte[] bytes = address.GetAddressBytes();
            bool foundZero = false;
            foreach (byte b in bytes)
            {
                for (int bit = 7; bit >= 0; bit--)
                {
                    bool one = ((b >> bit) & 1) == 1;
                    if (one && foundZero)
                    {
                        throw new InvalidOperationException("Le masque doit etre contigu.");
                    }
                    if (!one)
                    {
                        foundZero = true;
                    }
                }
            }
            return text;
        }

        private static string PrefixToMask(int prefix)
        {
            if (prefix < 0 || prefix > 32) return "";
            uint mask = prefix == 0 ? 0 : uint.MaxValue << (32 - prefix);
            return string.Format("{0}.{1}.{2}.{3}",
                (mask >> 24) & 255,
                (mask >> 16) & 255,
                (mask >> 8) & 255,
                mask & 255);
        }

        private static int ParseInt(string value, int fallback)
        {
            int parsed;
            return int.TryParse(value, out parsed) ? parsed : fallback;
        }

        private static bool IsInteger(string value)
        {
            int parsed;
            return int.TryParse(value, out parsed);
        }

        private void SetStatus(string message)
        {
            statusLabel.Text = message;
            statusStrip.Refresh();
        }

        private void ShowError(string message)
        {
            SetStatus("Erreur.");
            MessageBox.Show(message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
