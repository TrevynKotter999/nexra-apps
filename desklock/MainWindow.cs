using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace DeskLock
{
    public class MainWindow : Window
    {
        private const int MaxPresets = 5;

        private static readonly Brush CloseHoverBg = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
        private static readonly Brush ModalBackdrop = new SolidColorBrush(Color.FromArgb(0xB8, 0x00, 0x00, 0x00));

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private List<LayoutPreset> _presets = new List<LayoutPreset>();
        private LayoutPreset _selected;
        private bool _viewingLive = true;
        private bool _showPicturePreview = true;
        private AppSettings _settings;

        private List<MonitorConfig> _liveMonitors = new List<MonitorConfig>();
        private List<DesktopIconInfo> _liveIcons = new List<DesktopIconInfo>();
        private List<WindowLayoutInfo> _liveWindows = new List<WindowLayoutInfo>();
        private BitmapImage _livePreviewBmp;

        private StackPanel _presetListPanel;
        private Border _liveCard;
        private TextBlock _liveCardMeta;
        private TextBlock _slotsLabel;
        private Button _saveNewBtn;
        private TextBlock _liveSystemBadge;
        private TextBlock _statusText;

        private TextBlock _detailTitle;
        private TextBlock _detailMeta;
        private Button _primaryActionBtn;
        private Canvas _monitorCanvas;
        private Image _picturePreviewImage;
        private TextBlock _noPictureText;
        private Grid _pictureHost;
        private Border _canvasHost;
        private Button _tabPictureBtn;
        private Button _tabMapBtn;
        private TextBlock _detailStats;
        private Border _optionsCard;
        private CheckBox _chkMonitors;
        private CheckBox _chkIcons;
        private CheckBox _chkWindows;
        private Button _updateBtn;
        private Button _renameBtn;
        private Button _deleteBtn;
        private Button _refreshPreviewBtn;

        // In-app Modal Overlay
        private Grid _modalOverlay;
        private Border _modalCard;

        public MainWindow()
        {
            Title = "DeskLock";
            Width = 1040;
            Height = 700;
            MinWidth = 860;
            MinHeight = 580;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            WindowStyle = WindowStyle.None;

            var chrome = new WindowChrome
            {
                CaptionHeight = 46,
                CornerRadius = new CornerRadius(12),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6),
                UseAeroCaptionButtons = false
            };
            WindowChrome.SetWindowChrome(this, chrome);

            SourceInitialized += (s, e) => ApplyWindows11Frame();

            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                using (var ico = System.Drawing.Icon.ExtractAssociatedIcon(exePath))
                {
                    if (ico != null)
                    {
                        Icon = Imaging.CreateBitmapSourceFromHIcon(
                            ico.Handle,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                    }
                }
            }
            catch { }

            _settings = PresetStore.LoadSettings();
            ApplyTheme(_settings.LightMode);

            SetResourceReference(BackgroundProperty, "BgBrush");
            SetResourceReference(ForegroundProperty, "TextPrimary");

            BuildUi();
            CaptureLiveState(true);
            LoadPresets();

            if (_settings.AutoCheckUpdates)
                RunStartupAutoUpdateCheck();
        }

        private void ApplyTheme(bool light)
        {
            if (light)
            {
                Resources["BgBrush"] = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF6));
                Resources["Surface1"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
                Resources["Surface2"] = new SolidColorBrush(Color.FromRgb(0xEA, 0xEA, 0xEE));
                Resources["Surface3"] = new SolidColorBrush(Color.FromRgb(0xDC, 0xDC, 0xE2));
                Resources["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0xD4, 0xD4, 0xDC));
                Resources["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0x09, 0x09, 0x0B));
                Resources["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x52, 0x52, 0x5B));
                Resources["AccentBg"] = new SolidColorBrush(Color.FromRgb(0x09, 0x09, 0x0B));
                Resources["AccentHover"] = new SolidColorBrush(Color.FromRgb(0x27, 0x27, 0x2A));
                Resources["AccentFg"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
            }
            else
            {
                Resources["BgBrush"] = new SolidColorBrush(Color.FromRgb(0x09, 0x09, 0x0B));
                Resources["Surface1"] = new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x14));
                Resources["Surface2"] = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1D));
                Resources["Surface3"] = new SolidColorBrush(Color.FromRgb(0x22, 0x22, 0x28));
                Resources["BorderSubtle"] = new SolidColorBrush(Color.FromRgb(0x27, 0x27, 0x2E));
                Resources["TextPrimary"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
                Resources["TextMuted"] = new SolidColorBrush(Color.FromRgb(0x8E, 0x8E, 0x99));
                Resources["AccentBg"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
                Resources["AccentHover"] = new SolidColorBrush(Color.FromRgb(0xE4, 0xE4, 0xE7));
                Resources["AccentFg"] = new SolidColorBrush(Color.FromRgb(0x09, 0x09, 0x0B));
            }
            ApplyWindows11Frame();
            if (_monitorCanvas != null)
                Dispatcher.BeginInvoke(new Action(DrawMonitorPreview));
        }

        private void ApplyWindows11Frame()
        {
            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                int dark = _settings != null && _settings.LightMode ? 0 : 1;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
                int round = 2;
                DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));
            }
            catch { }
        }

        private void BuildUi()
        {
            var outerBorder = new Border { BorderThickness = new Thickness(1) };
            outerBorder.SetResourceReference(Border.BackgroundProperty, "BgBrush");
            outerBorder.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var shellGrid = new Grid();

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Windows 11 Custom Title Bar
            var titleBar = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(18, 0, 8, 0)
            };
            titleBar.SetResourceReference(Border.BackgroundProperty, "BgBrush");
            titleBar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var titleGrid = new Grid();
            titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var brandStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var logoBadge = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(6),
                ClipToBounds = true,
                Margin = new Thickness(0, 0, 10, 0)
            };
            if (Icon != null)
            {
                logoBadge.Child = new Image
                {
                    Source = Icon,
                    Stretch = Stretch.UniformToFill
                };
            }
            else
            {
                logoBadge.SetResourceReference(Border.BackgroundProperty, "AccentBg");
                var logoTxt = new TextBlock
                {
                    Text = "D",
                    FontWeight = FontWeights.Bold,
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                logoTxt.SetResourceReference(TextBlock.ForegroundProperty, "AccentFg");
                logoBadge.Child = logoTxt;
            }

            var appTitleTxt = new TextBlock
            {
                Text = "DeskLock",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            appTitleTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");

            var verPill = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(8, 2, 8, 2),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            verPill.SetResourceReference(Border.BackgroundProperty, "Surface2");
            verPill.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            var verTxt = new TextBlock { Text = "v" + AppUpdater.CurrentVersion, FontSize = 10 };
            verTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            verPill.Child = verTxt;

            brandStack.Children.Add(logoBadge);
            brandStack.Children.Add(appTitleTxt);
            brandStack.Children.Add(verPill);

            var titleRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _liveSystemBadge = new TextBlock
            {
                Text = "Detecting...",
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            _liveSystemBadge.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");

            var settingsBtn = CreateGhostButton("Settings");
            settingsBtn.Padding = new Thickness(10, 5, 10, 5);
            settingsBtn.Margin = new Thickness(0, 0, 10, 0);
            WindowChrome.SetIsHitTestVisibleInChrome(settingsBtn, true);
            settingsBtn.Click += (s, e) => OpenSettingsModal();

            var minBtn = CreateCaptionButton("—", false);
            minBtn.Click += (s, e) => WindowState = WindowState.Minimized;
            var maxBtn = CreateCaptionButton("□", false);
            maxBtn.Click += (s, e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            var closeBtn = CreateCaptionButton("✕", true);
            closeBtn.Click += (s, e) => Close();

            titleRight.Children.Add(_liveSystemBadge);
            titleRight.Children.Add(settingsBtn);
            titleRight.Children.Add(minBtn);
            titleRight.Children.Add(maxBtn);
            titleRight.Children.Add(closeBtn);

            Grid.SetColumn(brandStack, 0);
            Grid.SetColumn(titleRight, 1);
            titleGrid.Children.Add(brandStack);
            titleGrid.Children.Add(titleRight);
            titleBar.Child = titleGrid;
            Grid.SetRow(titleBar, 0);
            root.Children.Add(titleBar);

            // Body
            var body = new Grid { Margin = new Thickness(20, 18, 20, 16) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(310) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left Sidebar
            var leftCol = new Grid();
            leftCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftCol.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _saveNewBtn = CreatePrimaryButton("+  Save Current Layout");
            _saveNewBtn.Padding = new Thickness(16, 11, 16, 11);
            _saveNewBtn.FontSize = 13.5;
            _saveNewBtn.Click += (s, e) => PromptAndSaveNewPreset();
            Grid.SetRow(_saveNewBtn, 0);
            leftCol.Children.Add(_saveNewBtn);

            // Live Current Layout Card
            _liveCard = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 14, 0, 4),
                Cursor = Cursors.Hand
            };
            _liveCard.SetResourceReference(Border.BackgroundProperty, "Surface2");
            _liveCard.SetResourceReference(Border.BorderBrushProperty, "AccentBg");

            var liveGrid = new Grid();
            liveGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            liveGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            liveGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var liveDot = new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(2, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            liveDot.SetResourceReference(Border.BackgroundProperty, "AccentBg");

            var liveInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var liveTitle = new TextBlock
            {
                Text = "Current App Layout",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold
            };
            liveTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            _liveCardMeta = new TextBlock
            {
                Text = "Live desktop & monitors",
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 0)
            };
            _liveCardMeta.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            liveInfo.Children.Add(liveTitle);
            liveInfo.Children.Add(_liveCardMeta);

            var livePill = new Border
            {
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            livePill.SetResourceReference(Border.BackgroundProperty, "AccentBg");
            var livePillTxt = new TextBlock
            {
                Text = "LIVE",
                FontSize = 10,
                FontWeight = FontWeights.Bold
            };
            livePillTxt.SetResourceReference(TextBlock.ForegroundProperty, "AccentFg");
            livePill.Child = livePillTxt;

            Grid.SetColumn(liveDot, 0);
            Grid.SetColumn(liveInfo, 1);
            Grid.SetColumn(livePill, 2);
            liveGrid.Children.Add(liveDot);
            liveGrid.Children.Add(liveInfo);
            liveGrid.Children.Add(livePill);
            _liveCard.Child = liveGrid;
            _liveCard.MouseLeftButtonUp += (s, e) =>
            {
                _viewingLive = true;
                CaptureLiveState(true);
                RenderSidebar();
                RenderDetail();
            };
            Grid.SetRow(_liveCard, 1);
            leftCol.Children.Add(_liveCard);

            _slotsLabel = new TextBlock
            {
                Text = "SAVED PRESETS (0 / 5)",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(2, 16, 0, 8)
            };
            _slotsLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            Grid.SetRow(_slotsLabel, 2);
            leftCol.Children.Add(_slotsLabel);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _presetListPanel = new StackPanel();
            scroll.Content = _presetListPanel;
            Grid.SetRow(scroll, 3);
            leftCol.Children.Add(scroll);

            Grid.SetColumn(leftCol, 0);
            body.Children.Add(leftCol);

            // Right Detail Area
            var detailGrid = new Grid();
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var detailTop = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20, 16, 20, 16),
                Margin = new Thickness(0, 0, 0, 14)
            };
            detailTop.SetResourceReference(Border.BackgroundProperty, "Surface1");
            detailTop.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var metaStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _detailTitle = new TextBlock
            {
                Text = "Current App Layout",
                FontSize = 20,
                FontWeight = FontWeights.Bold
            };
            _detailTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            _detailMeta = new TextBlock
            {
                Text = "Live snapshot of your monitors, icons, and open apps",
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 0)
            };
            _detailMeta.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            metaStack.Children.Add(_detailTitle);
            metaStack.Children.Add(_detailMeta);

            _primaryActionBtn = CreatePrimaryButton("Save as Preset");
            _primaryActionBtn.Padding = new Thickness(18, 10, 18, 10);
            _primaryActionBtn.FontSize = 13;
            _primaryActionBtn.VerticalAlignment = VerticalAlignment.Center;
            _primaryActionBtn.Click += (s, e) =>
            {
                if (_viewingLive) PromptAndSaveNewPreset();
                else ApplySelectedPreset();
            };

            Grid.SetColumn(metaStack, 0);
            Grid.SetColumn(_primaryActionBtn, 1);
            topGrid.Children.Add(metaStack);
            topGrid.Children.Add(_primaryActionBtn);
            detailTop.Child = topGrid;
            Grid.SetRow(detailTop, 0);
            detailGrid.Children.Add(detailTop);

            // Preview Card
            var previewCard = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 0, 14)
            };
            previewCard.SetResourceReference(Border.BackgroundProperty, "Surface1");
            previewCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var previewLayout = new Grid();
            previewLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            previewLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            previewLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var previewHeader = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            previewHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            previewHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var previewLabel = new TextBlock
            {
                Text = "LAYOUT PREVIEW",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            previewLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");

            var tabsStack = new StackPanel { Orientation = Orientation.Horizontal };
            _refreshPreviewBtn = CreateGhostButton("Refresh");
            _refreshPreviewBtn.Padding = new Thickness(10, 5, 10, 5);
            _refreshPreviewBtn.FontSize = 11.5;
            _refreshPreviewBtn.Margin = new Thickness(0, 0, 8, 0);
            _refreshPreviewBtn.Click += (s, e) =>
            {
                CaptureLiveState(true);
                RenderSidebar();
                RenderDetail();
                SetStatus("Refreshed live desktop preview.");
            };

            _tabPictureBtn = CreateGhostButton("Picture Preview");
            _tabPictureBtn.Padding = new Thickness(12, 5, 12, 5);
            _tabPictureBtn.FontSize = 11.5;
            _tabPictureBtn.Margin = new Thickness(0, 0, 6, 0);
            _tabPictureBtn.Click += (s, e) => { _showPicturePreview = true; UpdatePreviewTabs(); };

            _tabMapBtn = CreateGhostButton("Monitor Map");
            _tabMapBtn.Padding = new Thickness(12, 5, 12, 5);
            _tabMapBtn.FontSize = 11.5;
            _tabMapBtn.Click += (s, e) => { _showPicturePreview = false; UpdatePreviewTabs(); };

            tabsStack.Children.Add(_refreshPreviewBtn);
            tabsStack.Children.Add(_tabPictureBtn);
            tabsStack.Children.Add(_tabMapBtn);

            Grid.SetColumn(previewLabel, 0);
            Grid.SetColumn(tabsStack, 1);
            previewHeader.Children.Add(previewLabel);
            previewHeader.Children.Add(tabsStack);
            Grid.SetRow(previewHeader, 0);
            previewLayout.Children.Add(previewHeader);

            var previewStage = new Grid();
            _pictureHost = new Grid { Cursor = Cursors.Hand };
            _pictureHost.MouseLeftButtonUp += (s, e) => OpenExpandedPreviewModal();
            var picBorder = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true
            };
            picBorder.SetResourceReference(Border.BackgroundProperty, "BgBrush");
            picBorder.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var picInner = new Grid();
            _picturePreviewImage = new Image
            {
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var expandHint = new Border
            {
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(10),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Opacity = 0.88
            };
            expandHint.SetResourceReference(Border.BackgroundProperty, "Surface2");
            expandHint.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            expandHint.BorderThickness = new Thickness(1);
            var expandHintTxt = new TextBlock { Text = "Click to enlarge", FontSize = 11 };
            expandHintTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            expandHint.Child = expandHintTxt;
            _noPictureText = new TextBlock
            {
                Text = "No picture preview captured yet. Click Update to capture one.",
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _noPictureText.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            picInner.Children.Add(_picturePreviewImage);
            picInner.Children.Add(expandHint);
            picInner.Children.Add(_noPictureText);
            picBorder.Child = picInner;
            _pictureHost.Children.Add(picBorder);

            _monitorCanvas = new Canvas { ClipToBounds = true, MinHeight = 190 };
            _monitorCanvas.SetResourceReference(Canvas.BackgroundProperty, "BgBrush");
            _canvasHost = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Child = _monitorCanvas,
                Visibility = Visibility.Collapsed
            };
            _canvasHost.SetResourceReference(Border.BackgroundProperty, "BgBrush");
            _canvasHost.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            previewStage.Children.Add(_pictureHost);
            previewStage.Children.Add(_canvasHost);
            Grid.SetRow(previewStage, 1);
            previewLayout.Children.Add(previewStage);

            _detailStats = new TextBlock
            {
                Text = "",
                FontSize = 12,
                Margin = new Thickness(0, 10, 0, 0)
            };
            _detailStats.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            Grid.SetRow(_detailStats, 2);
            previewLayout.Children.Add(_detailStats);

            previewCard.Child = previewLayout;
            Grid.SetRow(previewCard, 1);
            detailGrid.Children.Add(previewCard);

            // Bottom Options Card
            _optionsCard = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18, 14, 18, 14)
            };
            _optionsCard.SetResourceReference(Border.BackgroundProperty, "Surface1");
            _optionsCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var bottomGrid = new Grid();
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var checksPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _chkMonitors = CreateToggleSwitch("Monitors");
            _chkIcons = CreateToggleSwitch("Desktop Icons");
            _chkWindows = CreateToggleSwitch("App Windows");
            _chkMonitors.Checked += OnOptionChanged;
            _chkMonitors.Unchecked += OnOptionChanged;
            _chkIcons.Checked += OnOptionChanged;
            _chkIcons.Unchecked += OnOptionChanged;
            _chkWindows.Checked += OnOptionChanged;
            _chkWindows.Unchecked += OnOptionChanged;
            checksPanel.Children.Add(_chkMonitors);
            checksPanel.Children.Add(_chkIcons);
            checksPanel.Children.Add(_chkWindows);

            var managePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _updateBtn = CreateGhostButton("Update");
            _updateBtn.Margin = new Thickness(0, 0, 8, 0);
            _updateBtn.Click += (s, e) => UpdateSelectedPreset();

            _renameBtn = CreateGhostButton("Rename");
            _renameBtn.Margin = new Thickness(0, 0, 8, 0);
            _renameBtn.Click += (s, e) => RenameSelectedPreset();

            _deleteBtn = CreateGhostButton("Delete");
            _deleteBtn.Click += (s, e) => DeleteSelectedPreset();

            managePanel.Children.Add(_updateBtn);
            managePanel.Children.Add(_renameBtn);
            managePanel.Children.Add(_deleteBtn);

            Grid.SetColumn(checksPanel, 0);
            Grid.SetColumn(managePanel, 1);
            bottomGrid.Children.Add(checksPanel);
            bottomGrid.Children.Add(managePanel);
            _optionsCard.Child = bottomGrid;
            Grid.SetRow(_optionsCard, 2);
            detailGrid.Children.Add(_optionsCard);

            Grid.SetColumn(detailGrid, 2);
            body.Children.Add(detailGrid);

            Grid.SetRow(body, 1);
            root.Children.Add(body);

            // Status Bar
            var statusBar = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(20, 9, 20, 9)
            };
            statusBar.SetResourceReference(Border.BackgroundProperty, "BgBrush");
            statusBar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            _statusText = new TextBlock
            {
                Text = "Ready. Viewing your current live desktop & monitor layout.",
                FontSize = 11.5
            };
            _statusText.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            statusBar.Child = _statusText;
            Grid.SetRow(statusBar, 2);
            root.Children.Add(statusBar);

            // In-App Centered Modal Overlay (starts below titlebar at Row 1..2 or covers whole shell)
            _modalOverlay = new Grid
            {
                Background = ModalBackdrop,
                Visibility = Visibility.Collapsed
            };
            _modalOverlay.MouseDown += (s, e) =>
            {
                if (e.OriginalSource == _modalOverlay)
                    CloseModal();
            };

            _modalCard = new Border
            {
                Width = 520,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(28)
            };
            _modalCard.SetResourceReference(Border.BackgroundProperty, "Surface1");
            _modalCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            _modalOverlay.Children.Add(_modalCard);

            shellGrid.Children.Add(root);
            shellGrid.Children.Add(_modalOverlay);

            outerBorder.Child = shellGrid;
            Content = outerBorder;
            SizeChanged += (s, e) => DrawMonitorPreview();
            UpdatePreviewTabs();
        }

        private void OpenExpandedPreviewModal()
        {
            if (_picturePreviewImage == null || _picturePreviewImage.Source == null) return;

            var stack = new Grid();
            stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            stack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var top = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var title = new TextBlock
            {
                Text = _viewingLive ? "Current Desktop Layout" : (_selected != null ? _selected.Name : "Layout Preview"),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");

            var closeBtn = CreateGhostButton("Close");
            closeBtn.Click += (s, e) => CloseModal();
            Grid.SetColumn(title, 0);
            Grid.SetColumn(closeBtn, 1);
            top.Children.Add(title);
            top.Children.Add(closeBtn);
            Grid.SetRow(top, 0);
            stack.Children.Add(top);

            var imgBorder = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
                MaxHeight = Math.Max(360, ActualHeight - 160)
            };
            imgBorder.SetResourceReference(Border.BackgroundProperty, "BgBrush");
            imgBorder.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            imgBorder.Child = new Image
            {
                Source = _picturePreviewImage.Source,
                Stretch = Stretch.Uniform
            };
            Grid.SetRow(imgBorder, 1);
            stack.Children.Add(imgBorder);

            ShowModal(stack, Math.Max(740, ActualWidth - 80));
        }

        private void ShowModal(UIElement content, double width)
        {
            _modalCard.Width = width;
            _modalCard.Child = content;
            _modalOverlay.Visibility = Visibility.Visible;
        }

        private void CloseModal()
        {
            _modalOverlay.Visibility = Visibility.Collapsed;
            _modalCard.Child = null;
        }

        private Button CreateCaptionButton(string symbol, bool isClose)
        {
            var btn = new Button
            {
                Content = symbol,
                Width = 38,
                Height = 32,
                FontSize = 11,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btn.SetResourceReference(Control.ForegroundProperty, "TextPrimary");
            WindowChrome.SetIsHitTestVisibleInChrome(btn, true);

            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            template.VisualTree = border;

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            if (isClose)
                hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, CloseHoverBg, "bd"));
            else
                hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Surface2"), "bd"));
            template.Triggers.Add(hoverTrigger);

            btn.Template = template;
            return btn;
        }

        private Button CreatePrimaryButton(string text)
        {
            var btn = new Button
            {
                Content = text,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(16, 9, 16, 9),
                Cursor = Cursors.Hand
            };
            btn.SetResourceReference(Control.ForegroundProperty, "AccentFg");

            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.BackgroundProperty, new DynamicResourceExtension("AccentBg"));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            template.VisualTree = border;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("AccentHover"), "bd"));
            template.Triggers.Add(hover);

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Surface3"), "bd"));
            disabled.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("TextMuted")));
            template.Triggers.Add(disabled);

            btn.Template = template;
            return btn;
        }

        private Button CreateGhostButton(string text)
        {
            var btn = new Button
            {
                Content = text,
                FontWeight = FontWeights.Medium,
                Padding = new Thickness(12, 7, 12, 7),
                Cursor = Cursors.Hand
            };
            btn.SetResourceReference(Control.ForegroundProperty, "TextPrimary");

            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.BackgroundProperty, new DynamicResourceExtension("Surface2"));
            border.SetValue(Border.BorderBrushProperty, new DynamicResourceExtension("BorderSubtle"));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            template.VisualTree = border;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Surface3"), "bd"));
            template.Triggers.Add(hover);

            btn.Template = template;
            return btn;
        }

        private CheckBox CreateToggleSwitch(string label)
        {
            var chk = new CheckBox
            {
                Content = label,
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 18, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            chk.SetResourceReference(Control.ForegroundProperty, "TextPrimary");

            var template = new ControlTemplate(typeof(CheckBox));
            var row = new FrameworkElementFactory(typeof(StackPanel));
            row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

            var track = new FrameworkElementFactory(typeof(Border));
            track.Name = "track";
            track.SetValue(FrameworkElement.WidthProperty, 36.0);
            track.SetValue(FrameworkElement.HeightProperty, 20.0);
            track.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            track.SetValue(Border.BackgroundProperty, new DynamicResourceExtension("Surface3"));
            track.SetValue(Border.BorderBrushProperty, new DynamicResourceExtension("BorderSubtle"));
            track.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            track.SetValue(Border.PaddingProperty, new Thickness(2));

            var knob = new FrameworkElementFactory(typeof(Border));
            knob.Name = "knob";
            knob.SetValue(FrameworkElement.WidthProperty, 14.0);
            knob.SetValue(FrameworkElement.HeightProperty, 14.0);
            knob.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            knob.SetValue(Border.BackgroundProperty, new DynamicResourceExtension("TextMuted"));
            knob.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            track.AppendChild(knob);

            var txt = new FrameworkElementFactory(typeof(ContentPresenter));
            txt.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 0, 0, 0));
            txt.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            row.AppendChild(track);
            row.AppendChild(txt);
            template.VisualTree = row;

            var checkedTrigger = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("AccentBg"), "track"));
            checkedTrigger.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("AccentBg"), "track"));
            checkedTrigger.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("AccentFg"), "knob"));
            checkedTrigger.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "knob"));
            template.Triggers.Add(checkedTrigger);

            chk.Template = template;
            return chk;
        }

        private void UpdatePreviewTabs()
        {
            if (_showPicturePreview)
            {
                ApplyTabVisual(_tabPictureBtn, true);
                ApplyTabVisual(_tabMapBtn, false);
                _pictureHost.Visibility = Visibility.Visible;
                _canvasHost.Visibility = Visibility.Collapsed;
            }
            else
            {
                ApplyTabVisual(_tabPictureBtn, false);
                ApplyTabVisual(_tabMapBtn, true);
                _pictureHost.Visibility = Visibility.Collapsed;
                _canvasHost.Visibility = Visibility.Visible;
                Dispatcher.BeginInvoke(new Action(DrawMonitorPreview));
            }
        }

        private void ApplyTabVisual(Button btn, bool active)
        {
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.BackgroundProperty, new DynamicResourceExtension(active ? "AccentBg" : "Surface2"));
            border.SetValue(Border.BorderBrushProperty, new DynamicResourceExtension(active ? "AccentBg" : "BorderSubtle"));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            template.VisualTree = border;
            btn.Template = template;
            btn.SetResourceReference(Control.ForegroundProperty, active ? "AccentFg" : "TextPrimary");
        }

        private void SetStatus(string msg)
        {
            _statusText.Text = msg;
        }

        private void CaptureLiveState(bool captureScreenshot)
        {
            _liveMonitors = MonitorManager.CaptureCurrent();
            _liveIcons = DesktopIconManager.CaptureCurrent();
            _liveWindows = WindowLayoutManager.CaptureCurrent();

            _liveSystemBadge.Text = string.Format("{0} Monitor{1} · {2} Icons · {3} Apps",
                _liveMonitors.Count, _liveMonitors.Count == 1 ? "" : "s",
                _liveIcons.Count, _liveWindows.Count);

            if (_liveCardMeta != null)
            {
                _liveCardMeta.Text = string.Format("{0} monitors · {1} icons · {2} apps",
                    _liveMonitors.Count, _liveIcons.Count, _liveWindows.Count);
            }

            if (captureScreenshot)
            {
                string path = PreviewCapture.RenderDesktopPreview("live_preview", _liveMonitors, _liveIcons);
                _livePreviewBmp = LoadImageNoLock(path);
            }
        }

        private BitmapImage LoadImageNoLock(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        private void LoadPresets()
        {
            _presets = PresetStore.LoadAll();
            RenderSidebar();
            RenderDetail();
        }

        private void RenderSidebar()
        {
            _slotsLabel.Text = string.Format("SAVED PRESETS ({0} / {1})", _presets.Count, MaxPresets);
            _saveNewBtn.IsEnabled = _presets.Count < MaxPresets;
            _saveNewBtn.Content = _presets.Count < MaxPresets ? "+  Save Current Layout" : "5 / 5 Preset Slots Used";

            _liveCard.SetResourceReference(Border.BackgroundProperty, _viewingLive ? "Surface2" : "Surface1");
            _liveCard.SetResourceReference(Border.BorderBrushProperty, _viewingLive ? "AccentBg" : "BorderSubtle");

            _presetListPanel.Children.Clear();

            if (_presets.Count == 0)
            {
                var emptyBox = new Border
                {
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(14)
                };
                emptyBox.SetResourceReference(Border.BackgroundProperty, "Surface1");
                emptyBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
                var emptyTxt = new TextBlock
                {
                    Text = "No presets saved yet. Save up to 5 setups.",
                    FontSize = 12.5,
                    TextWrapping = TextWrapping.Wrap
                };
                emptyTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                emptyBox.Child = emptyTxt;
                _presetListPanel.Children.Add(emptyBox);
                return;
            }

            foreach (var preset in _presets)
            {
                bool isSelected = !_viewingLive && _selected != null && _selected.Id == preset.Id;
                var card = new Border
                {
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(11),
                    Margin = new Thickness(0, 0, 0, 8),
                    Cursor = Cursors.Hand
                };
                card.SetResourceReference(Border.BackgroundProperty, isSelected ? "Surface2" : "Surface1");
                card.SetResourceReference(Border.BorderBrushProperty, isSelected ? "AccentBg" : "BorderSubtle");

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var thumbImg = LoadImageNoLock(preset.PreviewImagePath);
                var thumbBox = new Border
                {
                    Width = 48,
                    Height = 30,
                    CornerRadius = new CornerRadius(6),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 10, 0),
                    ClipToBounds = true,
                    VerticalAlignment = VerticalAlignment.Center
                };
                thumbBox.SetResourceReference(Border.BackgroundProperty, "BgBrush");
                thumbBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
                if (thumbImg != null)
                {
                    thumbBox.Child = new Image { Source = thumbImg, Stretch = Stretch.UniformToFill };
                }
                else
                {
                    var mTxt = new TextBlock
                    {
                        Text = (preset.Monitors != null ? preset.Monitors.Count : 0) + "M",
                        FontSize = 11,
                        FontWeight = FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    mTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                    thumbBox.Child = mTxt;
                }

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var pName = new TextBlock
                {
                    Text = preset.Name,
                    FontSize = 13.5,
                    FontWeight = FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                pName.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                var pMeta = new TextBlock
                {
                    Text = string.Format("{0}M · {1} icons · {2} apps",
                        preset.Monitors != null ? preset.Monitors.Count : 0,
                        preset.Icons != null ? preset.Icons.Count : 0,
                        preset.Windows != null ? preset.Windows.Count : 0),
                    FontSize = 11,
                    Margin = new Thickness(0, 2, 0, 0)
                };
                pMeta.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                info.Children.Add(pName);
                info.Children.Add(pMeta);

                var quickApply = CreatePrimaryButton("Apply");
                quickApply.Padding = new Thickness(11, 5, 11, 5);
                quickApply.FontSize = 11.5;
                quickApply.VerticalAlignment = VerticalAlignment.Center;
                var captured = preset;
                quickApply.Click += (s, e) =>
                {
                    e.Handled = true;
                    _viewingLive = false;
                    _selected = captured;
                    RenderSidebar();
                    RenderDetail();
                    ApplySelectedPreset();
                };

                Grid.SetColumn(thumbBox, 0);
                Grid.SetColumn(info, 1);
                Grid.SetColumn(quickApply, 2);
                grid.Children.Add(thumbBox);
                grid.Children.Add(info);
                grid.Children.Add(quickApply);
                card.Child = grid;

                card.MouseLeftButtonUp += (s, e) =>
                {
                    _viewingLive = false;
                    _selected = captured;
                    RenderSidebar();
                    RenderDetail();
                };

                _presetListPanel.Children.Add(card);
            }
        }

        private void RenderDetail()
        {
            if (_viewingLive || _selected == null)
            {
                _viewingLive = true;
                _detailTitle.Text = "Current App Layout (Live)";
                _detailMeta.Text = "Live preview of your monitors, desktop icons, and open app windows";
                _primaryActionBtn.Content = _presets.Count < MaxPresets ? "Save as Preset" : "5 / 5 Slots Full";
                _primaryActionBtn.IsEnabled = _presets.Count < MaxPresets;
                _refreshPreviewBtn.Visibility = Visibility.Visible;
                _optionsCard.Visibility = Visibility.Collapsed;

                if (_livePreviewBmp != null)
                {
                    _picturePreviewImage.Source = _livePreviewBmp;
                    _picturePreviewImage.Visibility = Visibility.Visible;
                    _noPictureText.Visibility = Visibility.Collapsed;
                }
                else
                {
                    _picturePreviewImage.Source = null;
                    _picturePreviewImage.Visibility = Visibility.Collapsed;
                    _noPictureText.Visibility = Visibility.Visible;
                }

                string appNames = _liveWindows.Count > 0
                    ? string.Join(", ", _liveWindows.Select(w => w.ProcessName).Distinct().Take(5))
                    : "none";
                _detailStats.Text = string.Format("Live: {0} monitor(s) · {1} desktop icon(s) · {2} open window(s) ({3})",
                    _liveMonitors.Count, _liveIcons.Count, _liveWindows.Count, appNames);

                Dispatcher.BeginInvoke(new Action(DrawMonitorPreview));
                return;
            }

            _detailTitle.Text = _selected.Name;
            _detailMeta.Text = "Last updated " + (_selected.UpdatedAt ?? _selected.CreatedAt ?? "just now");
            _primaryActionBtn.Content = "Apply Preset";
            _primaryActionBtn.IsEnabled = true;
            _refreshPreviewBtn.Visibility = Visibility.Collapsed;
            _optionsCard.Visibility = Visibility.Visible;

            _chkMonitors.IsChecked = _selected.IncludeMonitors;
            _chkIcons.IsChecked = _selected.IncludeIcons;
            _chkWindows.IsChecked = _selected.IncludeWindows;

            var bmp = LoadImageNoLock(_selected.PreviewImagePath);
            if (bmp != null)
            {
                _picturePreviewImage.Source = bmp;
                _picturePreviewImage.Visibility = Visibility.Visible;
                _noPictureText.Visibility = Visibility.Collapsed;
            }
            else
            {
                _picturePreviewImage.Source = null;
                _picturePreviewImage.Visibility = Visibility.Collapsed;
                _noPictureText.Visibility = Visibility.Visible;
            }

            int monCount = _selected.Monitors != null ? _selected.Monitors.Count : 0;
            int iconCount = _selected.Icons != null ? _selected.Icons.Count : 0;
            int winCount = _selected.Windows != null ? _selected.Windows.Count : 0;
            _detailStats.Text = string.Format("Saved: {0} monitor(s) · {1} desktop icon(s) · {2} open window(s)",
                monCount, iconCount, winCount);

            Dispatcher.BeginInvoke(new Action(DrawMonitorPreview));
        }

        private void DrawMonitorPreview()
        {
            var monitors = _viewingLive ? _liveMonitors : (_selected != null ? _selected.Monitors : null);
            if (_monitorCanvas == null || monitors == null || monitors.Count == 0)
            {
                if (_monitorCanvas != null) _monitorCanvas.Children.Clear();
                return;
            }

            _monitorCanvas.Children.Clear();
            double cw = _monitorCanvas.ActualWidth;
            double ch = _monitorCanvas.ActualHeight;
            if (cw < 40 || ch < 40) return;

            int minX = monitors.Min(m => m.X);
            int minY = monitors.Min(m => m.Y);
            int maxX = monitors.Max(m => m.X + Math.Max(1, m.Width));
            int maxY = monitors.Max(m => m.Y + Math.Max(1, m.Height));

            double totalW = Math.Max(1, maxX - minX);
            double totalH = Math.Max(1, maxY - minY);
            double pad = 24;
            double scale = Math.Min((cw - pad * 2) / totalW, (ch - pad * 2) / totalH);

            double offsetX = (cw - totalW * scale) / 2.0;
            double offsetY = (ch - totalH * scale) / 2.0;

            int idx = 1;
            foreach (var m in monitors)
            {
                double rx = offsetX + (m.X - minX) * scale;
                double ry = offsetY + (m.Y - minY) * scale;
                double rw = Math.Max(42, m.Width * scale);
                double rh = Math.Max(30, m.Height * scale);

                var box = new Border
                {
                    Width = rw,
                    Height = rh,
                    BorderThickness = new Thickness(m.IsPrimary ? 2 : 1),
                    CornerRadius = new CornerRadius(8)
                };
                box.SetResourceReference(Border.BackgroundProperty, m.IsPrimary ? "Surface2" : "Surface1");
                box.SetResourceReference(Border.BorderBrushProperty, m.IsPrimary ? "AccentBg" : "TextMuted");

                var labelStack = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                var lbl1 = new TextBlock
                {
                    Text = m.IsPrimary ? string.Format("{0} · PRIMARY", idx) : idx.ToString(),
                    FontWeight = FontWeights.Bold,
                    FontSize = 11,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                lbl1.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                var lbl2 = new TextBlock
                {
                    Text = string.Format("{0}×{1}", m.Width, m.Height),
                    FontSize = 10,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                lbl2.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");

                labelStack.Children.Add(lbl1);
                labelStack.Children.Add(lbl2);
                box.Child = labelStack;
                Canvas.SetLeft(box, rx);
                Canvas.SetTop(box, ry);
                _monitorCanvas.Children.Add(box);
                idx++;
            }
        }

        private void OnOptionChanged(object sender, RoutedEventArgs e)
        {
            if (_selected == null) return;
            _selected.IncludeMonitors = _chkMonitors.IsChecked == true;
            _selected.IncludeIcons = _chkIcons.IsChecked == true;
            _selected.IncludeWindows = _chkWindows.IsChecked == true;
            PresetStore.SaveAll(_presets);
        }

        private void ShowNameModal(string title, string initialValue, Action<string> onConfirm)
        {
            var stack = new StackPanel();
            var titleTxt = new TextBlock
            {
                Text = title,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 12)
            };
            titleTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            stack.Children.Add(titleTxt);

            var input = new TextBox
            {
                Text = initialValue ?? "",
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9),
                FontSize = 14
            };
            input.SetResourceReference(Control.BackgroundProperty, "Surface2");
            input.SetResourceReference(Control.ForegroundProperty, "TextPrimary");
            input.SetResourceReference(TextBox.CaretBrushProperty, "TextPrimary");
            input.SetResourceReference(Control.BorderBrushProperty, "BorderSubtle");
            stack.Children.Add(input);

            var chips = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            foreach (var suggestion in new[] { "Mom's House", "Dad's House" })
            {
                var chip = CreateGhostButton(suggestion);
                chip.Padding = new Thickness(12, 5, 12, 5);
                chip.FontSize = 11.5;
                chip.Margin = new Thickness(0, 0, 8, 0);
                string val = suggestion;
                chip.Click += (s, e) => { input.Text = val; input.CaretIndex = val.Length; input.Focus(); };
                chips.Children.Add(chip);
            }
            stack.Children.Add(chips);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };
            var cancelBtn = CreateGhostButton("Cancel");
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += (s, e) => CloseModal();

            var okBtn = CreatePrimaryButton("Save");
            okBtn.Click += (s, e) =>
            {
                string val = (input.Text ?? "").Trim();
                if (!string.IsNullOrWhiteSpace(val))
                {
                    CloseModal();
                    onConfirm(val);
                }
            };

            input.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) okBtn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                else if (e.Key == Key.Escape) CloseModal();
            };

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(okBtn);
            stack.Children.Add(btnRow);

            ShowModal(stack, 440);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                input.Focus();
                input.SelectAll();
            }));
        }

        private void PromptAndSaveNewPreset()
        {
            if (_presets.Count >= MaxPresets)
            {
                SetStatus("You already have 5 presets saved. Update or delete one first.");
                return;
            }

            string defaultName = string.Format("Setup {0}", _presets.Count + 1);
            ShowNameModal("Save Current Layout", defaultName, name =>
            {
                string now = DateTime.Now.ToString("MMM d, yyyy h:mm tt");
                var preset = new LayoutPreset
                {
                    Name = name,
                    CreatedAt = now,
                    UpdatedAt = now,
                    Monitors = MonitorManager.CaptureCurrent(),
                    Icons = DesktopIconManager.CaptureCurrent(),
                    Windows = WindowLayoutManager.CaptureCurrent()
                };
                preset.PreviewImagePath = PreviewCapture.RenderDesktopPreview(preset.Id, preset.Monitors, preset.Icons);

                _presets.Insert(0, preset);
                _selected = preset;
                _viewingLive = false;
                PresetStore.SaveAll(_presets);
                CaptureLiveState(false);
                RenderSidebar();
                RenderDetail();
                SetStatus(string.Format("Saved \"{0}\" ({1}/5 presets used).", preset.Name, _presets.Count));
            });
        }

        private void UpdateSelectedPreset()
        {
            if (_selected == null) return;
            _selected.Monitors = MonitorManager.CaptureCurrent();
            _selected.Icons = DesktopIconManager.CaptureCurrent();
            _selected.Windows = WindowLayoutManager.CaptureCurrent();
            _selected.PreviewImagePath = PreviewCapture.RenderDesktopPreview(_selected.Id, _selected.Monitors, _selected.Icons);
            _selected.UpdatedAt = DateTime.Now.ToString("MMM d, yyyy h:mm tt");
            PresetStore.SaveAll(_presets);
            CaptureLiveState(false);
            RenderSidebar();
            RenderDetail();
            SetStatus(string.Format("Updated \"{0}\" with current layout and picture preview.", _selected.Name));
        }

        private void RenameSelectedPreset()
        {
            if (_selected == null) return;
            ShowNameModal("Rename Preset", _selected.Name, name =>
            {
                _selected.Name = name;
                PresetStore.SaveAll(_presets);
                RenderSidebar();
                RenderDetail();
                SetStatus(string.Format("Renamed preset to \"{0}\".", _selected.Name));
            });
        }

        private void DeleteSelectedPreset()
        {
            if (_selected == null) return;
            var res = MessageBox.Show(
                string.Format("Delete preset \"{0}\"?", _selected.Name),
                "DeskLock",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (res != MessageBoxResult.Yes) return;

            string deletedName = _selected.Name;
            string previewPath = _selected.PreviewImagePath;
            _presets.RemoveAll(p => p.Id == _selected.Id);
            _selected = _presets.Count > 0 ? _presets[0] : null;
            if (_selected == null) _viewingLive = true;
            PresetStore.SaveAll(_presets);

            try
            {
                if (!string.IsNullOrWhiteSpace(previewPath) && File.Exists(previewPath))
                    File.Delete(previewPath);
            }
            catch { }

            RenderSidebar();
            RenderDetail();
            SetStatus(string.Format("Deleted \"{0}\".", deletedName));
        }

        private void ApplySelectedPreset()
        {
            if (_selected == null) return;

            var parts = new List<string>();

            if (_selected.IncludeMonitors)
            {
                int applied;
                string monMsg = MonitorManager.ApplyLayout(_selected.Monitors, out applied);
                parts.Add(monMsg);
            }

            if (_selected.IncludeIcons)
            {
                int iconCount = DesktopIconManager.RestoreLayout(_selected.Icons);
                parts.Add(string.Format("restored {0} desktop icon(s)", iconCount));
            }

            if (_selected.IncludeWindows)
            {
                int winCount = WindowLayoutManager.RestoreLayout(_selected.Windows);
                parts.Add(string.Format("repositioned {0} window(s)", winCount));
            }

            CaptureLiveState(false);
            SetStatus(string.Format("Applied \"{0}\": {1}", _selected.Name, string.Join(", ", parts)));
        }

        private void RunStartupAutoUpdateCheck()
        {
            Task.Run(() =>
            {
                var res = AppUpdater.CheckForUpdates();
                if (res.Success && res.UpdateAvailable)
                {
                    Dispatcher.Invoke(() =>
                    {
                        SetStatus(string.Format("Update v{0} found — installing automatically...", res.LatestVersion));
                    });
                    string err;
                    if (AppUpdater.DownloadAndInstallUpdate(res.DownloadUrl, out err))
                    {
                        Dispatcher.Invoke(() => Application.Current.Shutdown());
                    }
                    else
                    {
                        Dispatcher.Invoke(() =>
                        {
                            SetStatus("Auto-update failed: " + (err ?? "unknown error"));
                        });
                    }
                }
            });
        }

        private void OpenSettingsModal()
        {
            var stack = new StackPanel();

            var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 18) };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel();
            var titleTxt = new TextBlock
            {
                Text = "Settings",
                FontSize = 22,
                FontWeight = FontWeights.Bold
            };
            titleTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            var verTxt = new TextBlock
            {
                Text = "DeskLock v" + AppUpdater.CurrentVersion,
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 0)
            };
            verTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
            titleStack.Children.Add(titleTxt);
            titleStack.Children.Add(verTxt);

            var topCloseBtn = CreateGhostButton("✕");
            topCloseBtn.Padding = new Thickness(10, 5, 10, 5);
            topCloseBtn.VerticalAlignment = VerticalAlignment.Top;
            topCloseBtn.Click += (s, e) => CloseModal();

            Grid.SetColumn(titleStack, 0);
            Grid.SetColumn(topCloseBtn, 1);
            headerGrid.Children.Add(titleStack);
            headerGrid.Children.Add(topCloseBtn);
            stack.Children.Add(headerGrid);

            // Appearance & Update Toggles
            var togglesCard = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 0, 0, 14)
            };
            togglesCard.SetResourceReference(Border.BackgroundProperty, "Surface2");
            togglesCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var togglesStack = new StackPanel();
            var lightChk = CreateToggleSwitch("Light Mode (switch between Dark and Light theme)");
            lightChk.IsChecked = _settings.LightMode;
            lightChk.Margin = new Thickness(0, 0, 0, 14);
            lightChk.Checked += (s, e) =>
            {
                _settings.LightMode = true;
                PresetStore.SaveSettings(_settings);
                ApplyTheme(true);
            };
            lightChk.Unchecked += (s, e) =>
            {
                _settings.LightMode = false;
                PresetStore.SaveSettings(_settings);
                ApplyTheme(false);
            };

            var autoChk = CreateToggleSwitch("Automatically update when a new version is released");
            autoChk.IsChecked = _settings.AutoCheckUpdates;
            autoChk.Margin = new Thickness(0);
            autoChk.Checked += (s, e) => { _settings.AutoCheckUpdates = true; PresetStore.SaveSettings(_settings); };
            autoChk.Unchecked += (s, e) => { _settings.AutoCheckUpdates = false; PresetStore.SaveSettings(_settings); };

            togglesStack.Children.Add(lightChk);
            togglesStack.Children.Add(autoChk);
            togglesCard.Child = togglesStack;
            stack.Children.Add(togglesCard);

            // Update Current Saved Layout Box
            var layoutBox = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 0, 0, 14)
            };
            layoutBox.SetResourceReference(Border.BackgroundProperty, "Surface2");
            layoutBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var layoutStack = new StackPanel();
            var targetPreset = _selected ?? (_presets.Count > 0 ? _presets[0] : null);
            var layoutDesc = new TextBlock
            {
                Text = targetPreset != null
                    ? string.Format("Overwrite \"{0}\" with your current desktop, monitor, and window layout.", targetPreset.Name)
                    : "No saved presets yet. Save a layout preset first to update it here.",
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            layoutDesc.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");

            var updateSavedLayoutBtn = CreatePrimaryButton("Update Your Current Saved Layout");
            updateSavedLayoutBtn.HorizontalAlignment = HorizontalAlignment.Left;
            updateSavedLayoutBtn.IsEnabled = targetPreset != null;
            updateSavedLayoutBtn.Click += (s, e) =>
            {
                if (targetPreset == null) return;
                _selected = targetPreset;
                _viewingLive = false;
                UpdateSelectedPreset();
                layoutDesc.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                layoutDesc.Text = string.Format("Updated \"{0}\" with your current layout.", targetPreset.Name);
            };

            layoutStack.Children.Add(layoutDesc);
            layoutStack.Children.Add(updateSavedLayoutBtn);
            layoutBox.Child = layoutStack;
            stack.Children.Add(layoutBox);

            // Updates Box
            var updateBox = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 0, 0, 18)
            };
            updateBox.SetResourceReference(Border.BackgroundProperty, "Surface2");
            updateBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var updateStack = new StackPanel();
            var updateStatus = new TextBlock
            {
                Text = "Click below to check for DeskLock updates.",
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };
            updateStatus.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal };
            var checkBtn = CreatePrimaryButton("Check for Updates");
            var installNowBtn = CreatePrimaryButton("Update Now");
            installNowBtn.Margin = new Thickness(8, 0, 0, 0);
            installNowBtn.Visibility = Visibility.Collapsed;

            string pendingDownloadUrl = null;

            checkBtn.Click += async (s, e) =>
            {
                checkBtn.IsEnabled = false;
                checkBtn.Content = "Checking...";
                updateStatus.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                updateStatus.Text = "Checking for updates...";
                installNowBtn.Visibility = Visibility.Collapsed;

                var res = await Task.Run(() => AppUpdater.CheckForUpdates());

                checkBtn.IsEnabled = true;
                checkBtn.Content = "Check for Updates";

                if (!res.Success)
                {
                    updateStatus.SetResourceReference(TextBlock.ForegroundProperty, "TextMuted");
                    updateStatus.Text = "Could not check for updates: " + res.ErrorMessage;
                }
                else if (res.UpdateAvailable)
                {
                    pendingDownloadUrl = res.DownloadUrl;
                    updateStatus.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                    updateStatus.Text = string.Format("You have another update available: v{0}", res.LatestVersion);
                    installNowBtn.Visibility = Visibility.Visible;
                }
                else
                {
                    updateStatus.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                    updateStatus.Text = string.Format("You're up to date (v{0}).", AppUpdater.CurrentVersion);
                }
            };

            installNowBtn.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(pendingDownloadUrl)) return;
                installNowBtn.IsEnabled = false;
                installNowBtn.Content = "Updating...";
                updateStatus.Text = "Downloading update and restarting DeskLock...";

                string err = null;
                bool ok = await Task.Run(() => AppUpdater.DownloadAndInstallUpdate(pendingDownloadUrl, out err));
                if (ok)
                {
                    CloseModal();
                    Application.Current.Shutdown();
                }
                else
                {
                    installNowBtn.IsEnabled = true;
                    installNowBtn.Content = "Update Now";
                    updateStatus.Text = "Update failed: " + (err ?? "unknown error");
                }
            };

            btnRow.Children.Add(checkBtn);
            btnRow.Children.Add(installNowBtn);
            updateStack.Children.Add(updateStatus);
            updateStack.Children.Add(btnRow);
            updateBox.Child = updateStack;
            stack.Children.Add(updateBox);

            // Footer row: Create Desktop Shortcut + Close
            var footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var shortcutBtn = CreateGhostButton("Create Desktop Shortcut");
            shortcutBtn.HorizontalAlignment = HorizontalAlignment.Left;
            shortcutBtn.Click += (s, e) =>
            {
                ShortcutHelper.CreateDesktopAndStartMenuShortcuts();
                updateStatus.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                updateStatus.Text = "Desktop and Start Menu shortcuts created.";
            };

            var closeBtn = CreateGhostButton("Close");
            closeBtn.HorizontalAlignment = HorizontalAlignment.Right;
            closeBtn.Click += (s, e) => CloseModal();

            Grid.SetColumn(shortcutBtn, 0);
            Grid.SetColumn(closeBtn, 1);
            footerGrid.Children.Add(shortcutBtn);
            footerGrid.Children.Add(closeBtn);
            stack.Children.Add(footerGrid);

            ShowModal(stack, 540);
        }
    }
}
