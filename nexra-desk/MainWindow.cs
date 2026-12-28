using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace NexraDesk
{
    public class MainWindow : Window
    {
        private static readonly Brush BgBlack = new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x00));
        private static readonly Brush SurfaceBrush = new SolidColorBrush(Color.FromRgb(0x0F, 0x0F, 0x12));
        private static readonly Brush SurfaceHoverBrush = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1C));
        private static readonly Brush BorderBrushDim = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x30));
        private static readonly Brush WhiteBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
        private static readonly Brush MutedBrush = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0xA6));
        private static readonly Brush BlackTextBrush = new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x00));

        private List<LayoutPreset> _presets = new List<LayoutPreset>();
        private LayoutPreset _selected;

        private StackPanel _presetListPanel;
        private TextBlock _liveSystemBadge;
        private TextBlock _statusText;

        private Grid _detailPanel;
        private Border _emptyStatePanel;
        private TextBlock _detailTitle;
        private TextBlock _detailMeta;
        private Canvas _monitorCanvas;
        private TextBlock _detailStats;
        private CheckBox _chkMonitors;
        private CheckBox _chkIcons;
        private CheckBox _chkWindows;

        public MainWindow()
        {
            Title = "Nexra Desk";
            Width = 940;
            Height = 640;
            MinWidth = 780;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = BgBlack;
            Foreground = WhiteBrush;
            FontFamily = new FontFamily("Segoe UI");

            BuildUi();
            LoadPresets();
            RefreshLiveBadge();
        }

        private void BuildUi()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header
            var header = new Border
            {
                Background = BgBlack,
                BorderBrush = BorderBrushDim,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(24, 16, 24, 16)
            };
            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var brandStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var logoBadge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(9),
                Background = WhiteBrush,
                Margin = new Thickness(0, 0, 12, 0),
                Child = new TextBlock
                {
                    Text = "N",
                    Foreground = BlackTextBrush,
                    FontWeight = FontWeights.Bold,
                    FontSize = 18,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = "NEXRA DESK",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = WhiteBrush
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "Monitor & Desktop Layout Presets",
                FontSize = 12,
                Foreground = MutedBrush
            });
            brandStack.Children.Add(logoBadge);
            brandStack.Children.Add(titleStack);

            var rightHeader = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _liveSystemBadge = new TextBlock
            {
                Text = "Detecting...",
                Foreground = MutedBrush,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            };
            var refreshBtn = CreateSecondaryButton("Refresh");
            refreshBtn.Padding = new Thickness(12, 6, 12, 6);
            refreshBtn.Click += (s, e) =>
            {
                RefreshLiveBadge();
                SetStatus("Refreshed current monitor and desktop icon counts.");
            };
            rightHeader.Children.Add(_liveSystemBadge);
            rightHeader.Children.Add(refreshBtn);

            Grid.SetColumn(brandStack, 0);
            Grid.SetColumn(rightHeader, 1);
            headerGrid.Children.Add(brandStack);
            headerGrid.Children.Add(rightHeader);
            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Main content
            var body = new Grid { Margin = new Thickness(24, 20, 24, 16) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(310) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left column: Save button + Presets list
            var leftCol = new Grid();
            leftCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftCol.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var saveNewBtn = CreatePrimaryButton("+ Save Current Layout");
            saveNewBtn.Padding = new Thickness(16, 12, 16, 12);
            saveNewBtn.FontSize = 14;
            saveNewBtn.Click += (s, e) => PromptAndSaveNewPreset();
            Grid.SetRow(saveNewBtn, 0);
            leftCol.Children.Add(saveNewBtn);

            var listLabel = new TextBlock
            {
                Text = "SAVED PRESETS",
                Foreground = MutedBrush,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(2, 18, 0, 10)
            };
            Grid.SetRow(listLabel, 1);
            leftCol.Children.Add(listLabel);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            _presetListPanel = new StackPanel();
            scroll.Content = _presetListPanel;
            Grid.SetRow(scroll, 2);
            leftCol.Children.Add(scroll);

            Grid.SetColumn(leftCol, 0);
            body.Children.Add(leftCol);

            // Right column: Detail or Empty State
            var rightHost = new Grid();

            _emptyStatePanel = new Border
            {
                Background = SurfaceBrush,
                BorderBrush = BorderBrushDim,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(32),
                VerticalAlignment = VerticalAlignment.Stretch
            };
            var emptyStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                MaxWidth = 380
            };
            emptyStack.Children.Add(new TextBlock
            {
                Text = "No preset selected",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = WhiteBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8)
            });
            emptyStack.Children.Add(new TextBlock
            {
                Text = "Save your monitor arrangement, desktop icon positions, and open app windows as a preset. Switch between Mom's and Dad's setups in one click.",
                FontSize = 13,
                Foreground = MutedBrush,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20)
            });
            var emptySaveBtn = CreatePrimaryButton("Save Current Setup");
            emptySaveBtn.HorizontalAlignment = HorizontalAlignment.Center;
            emptySaveBtn.Click += (s, e) => PromptAndSaveNewPreset();
            emptyStack.Children.Add(emptySaveBtn);
            _emptyStatePanel.Child = emptyStack;

            _detailPanel = new Grid { Visibility = Visibility.Collapsed };
            _detailPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _detailPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _detailPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Detail Header Card
            var detailTop = new Border
            {
                Background = SurfaceBrush,
                BorderBrush = BorderBrushDim,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 0, 0, 14)
            };
            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var metaStack = new StackPanel();
            _detailTitle = new TextBlock
            {
                Text = "Preset Name",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = WhiteBrush
            };
            _detailMeta = new TextBlock
            {
                Text = "Updated",
                FontSize = 12,
                Foreground = MutedBrush,
                Margin = new Thickness(0, 4, 0, 0)
            };
            metaStack.Children.Add(_detailTitle);
            metaStack.Children.Add(_detailMeta);

            var applyBigBtn = CreatePrimaryButton("Apply Preset");
            applyBigBtn.Padding = new Thickness(20, 11, 20, 11);
            applyBigBtn.FontSize = 14;
            applyBigBtn.VerticalAlignment = VerticalAlignment.Center;
            applyBigBtn.Click += (s, e) => ApplySelectedPreset();

            Grid.SetColumn(metaStack, 0);
            Grid.SetColumn(applyBigBtn, 1);
            topGrid.Children.Add(metaStack);
            topGrid.Children.Add(applyBigBtn);
            detailTop.Child = topGrid;
            Grid.SetRow(detailTop, 0);
            _detailPanel.Children.Add(detailTop);

            // Monitor Preview Canvas Card
            var previewCard = new Border
            {
                Background = SurfaceBrush,
                BorderBrush = BorderBrushDim,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18),
                Margin = new Thickness(0, 0, 0, 14)
            };
            var previewGrid = new Grid();
            previewGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            previewGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            previewGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            previewGrid.Children.Add(new TextBlock
            {
                Text = "MONITOR LAYOUT PREVIEW",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = MutedBrush,
                Margin = new Thickness(0, 0, 0, 10)
            });

            _monitorCanvas = new Canvas
            {
                ClipToBounds = true,
                Background = BgBlack,
                MinHeight = 170
            };
            var canvasBorder = new Border
            {
                Background = BgBlack,
                BorderBrush = BorderBrushDim,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Child = _monitorCanvas
            };
            Grid.SetRow(canvasBorder, 1);
            previewGrid.Children.Add(canvasBorder);

            _detailStats = new TextBlock
            {
                Text = "",
                Foreground = MutedBrush,
                FontSize = 12,
                Margin = new Thickness(0, 10, 0, 0)
            };
            Grid.SetRow(_detailStats, 2);
            previewGrid.Children.Add(_detailStats);

            previewCard.Child = previewGrid;
            Grid.SetRow(previewCard, 1);
            _detailPanel.Children.Add(previewCard);

            // Options & Management Card
            var bottomCard = new Border
            {
                Background = SurfaceBrush,
                BorderBrush = BorderBrushDim,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18)
            };
            var bottomGrid = new Grid();
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var checksPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _chkMonitors = CreateStyledCheckBox("Monitor Layout");
            _chkIcons = CreateStyledCheckBox("Desktop Icons");
            _chkWindows = CreateStyledCheckBox("Open Windows");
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
            var updateBtn = CreateSecondaryButton("Update");
            updateBtn.Margin = new Thickness(0, 0, 8, 0);
            updateBtn.Click += (s, e) => UpdateSelectedPreset();

            var renameBtn = CreateSecondaryButton("Rename");
            renameBtn.Margin = new Thickness(0, 0, 8, 0);
            renameBtn.Click += (s, e) => RenameSelectedPreset();

            var deleteBtn = CreateSecondaryButton("Delete");
            deleteBtn.Click += (s, e) => DeleteSelectedPreset();

            managePanel.Children.Add(updateBtn);
            managePanel.Children.Add(renameBtn);
            managePanel.Children.Add(deleteBtn);

            Grid.SetColumn(checksPanel, 0);
            Grid.SetColumn(managePanel, 1);
            bottomGrid.Children.Add(checksPanel);
            bottomGrid.Children.Add(managePanel);
            bottomCard.Child = bottomGrid;
            Grid.SetRow(bottomCard, 2);
            _detailPanel.Children.Add(bottomCard);

            rightHost.Children.Add(_emptyStatePanel);
            rightHost.Children.Add(_detailPanel);
            Grid.SetColumn(rightHost, 2);
            body.Children.Add(rightHost);

            Grid.SetRow(body, 1);
            root.Children.Add(body);

            // Status Bar
            var statusBar = new Border
            {
                Background = BgBlack,
                BorderBrush = BorderBrushDim,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(24, 10, 24, 10)
            };
            _statusText = new TextBlock
            {
                Text = "Ready. Click a preset to apply your monitor layout and desktop icons.",
                Foreground = MutedBrush,
                FontSize = 12
            };
            statusBar.Child = _statusText;
            Grid.SetRow(statusBar, 2);
            root.Children.Add(statusBar);

            Content = root;
            SizeChanged += (s, e) => DrawMonitorPreview();
        }

        private Button CreatePrimaryButton(string text)
        {
            return new Button
            {
                Content = text,
                Background = WhiteBrush,
                Foreground = BlackTextBrush,
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(16, 9, 16, 9),
                Cursor = Cursors.Hand
            };
        }

        private Button CreateSecondaryButton(string text)
        {
            return new Button
            {
                Content = text,
                Background = SurfaceHoverBrush,
                Foreground = WhiteBrush,
                BorderBrush = BorderBrushDim,
                BorderThickness = new Thickness(1),
                FontWeight = FontWeights.Medium,
                Padding = new Thickness(12, 7, 12, 7),
                Cursor = Cursors.Hand
            };
        }

        private CheckBox CreateStyledCheckBox(string label)
        {
            return new CheckBox
            {
                Content = label,
                Foreground = WhiteBrush,
                FontSize = 12,
                Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private void SetStatus(string msg)
        {
            _statusText.Text = msg;
        }

        private void RefreshLiveBadge()
        {
            var monitors = MonitorManager.CaptureCurrent();
            var icons = DesktopIconManager.CaptureCurrent();
            _liveSystemBadge.Text = string.Format("{0} Monitor{1} · {2} Desktop Icon{3}",
                monitors.Count, monitors.Count == 1 ? "" : "s",
                icons.Count, icons.Count == 1 ? "" : "s");
        }

        private void LoadPresets()
        {
            _presets = PresetStore.LoadAll();
            if (_presets.Count > 0 && _selected == null)
                _selected = _presets[0];
            RenderPresetList();
            RenderDetail();
        }

        private void RenderPresetList()
        {
            _presetListPanel.Children.Clear();

            if (_presets.Count == 0)
            {
                _presetListPanel.Children.Add(new Border
                {
                    Background = SurfaceBrush,
                    BorderBrush = BorderBrushDim,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(16),
                    Child = new TextBlock
                    {
                        Text = "No presets saved yet.",
                        Foreground = MutedBrush,
                        FontSize = 13
                    }
                });
                return;
            }

            foreach (var preset in _presets)
            {
                bool isSelected = _selected != null && _selected.Id == preset.Id;
                var card = new Border
                {
                    Background = isSelected ? SurfaceHoverBrush : SurfaceBrush,
                    BorderBrush = isSelected ? WhiteBrush : BorderBrushDim,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(14),
                    Margin = new Thickness(0, 0, 0, 10),
                    Cursor = Cursors.Hand
                };

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock
                {
                    Text = preset.Name,
                    Foreground = WhiteBrush,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                info.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} monitors · {1} icons",
                        preset.Monitors != null ? preset.Monitors.Count : 0,
                        preset.Icons != null ? preset.Icons.Count : 0),
                    Foreground = MutedBrush,
                    FontSize = 11,
                    Margin = new Thickness(0, 3, 0, 0)
                });

                var quickApply = CreatePrimaryButton("Apply");
                quickApply.Padding = new Thickness(12, 6, 12, 6);
                quickApply.FontSize = 12;
                quickApply.VerticalAlignment = VerticalAlignment.Center;
                var captured = preset;
                quickApply.Click += (s, e) =>
                {
                    e.Handled = true;
                    _selected = captured;
                    RenderPresetList();
                    RenderDetail();
                    ApplySelectedPreset();
                };

                Grid.SetColumn(info, 0);
                Grid.SetColumn(quickApply, 1);
                grid.Children.Add(info);
                grid.Children.Add(quickApply);
                card.Child = grid;

                card.MouseLeftButtonUp += (s, e) =>
                {
                    _selected = captured;
                    RenderPresetList();
                    RenderDetail();
                };

                _presetListPanel.Children.Add(card);
            }
        }

        private void RenderDetail()
        {
            if (_selected == null)
            {
                _emptyStatePanel.Visibility = Visibility.Visible;
                _detailPanel.Visibility = Visibility.Collapsed;
                return;
            }

            _emptyStatePanel.Visibility = Visibility.Collapsed;
            _detailPanel.Visibility = Visibility.Visible;

            _detailTitle.Text = _selected.Name;
            _detailMeta.Text = "Last updated " + (_selected.UpdatedAt ?? _selected.CreatedAt ?? "just now");

            _chkMonitors.IsChecked = _selected.IncludeMonitors;
            _chkIcons.IsChecked = _selected.IncludeIcons;
            _chkWindows.IsChecked = _selected.IncludeWindows;

            int monCount = _selected.Monitors != null ? _selected.Monitors.Count : 0;
            int iconCount = _selected.Icons != null ? _selected.Icons.Count : 0;
            int winCount = _selected.Windows != null ? _selected.Windows.Count : 0;
            _detailStats.Text = string.Format("Saved: {0} monitor(s), {1} desktop icon(s), {2} open window(s).",
                monCount, iconCount, winCount);

            Dispatcher.BeginInvoke(new Action(DrawMonitorPreview));
        }

        private void DrawMonitorPreview()
        {
            if (_monitorCanvas == null || _selected == null || _selected.Monitors == null || _selected.Monitors.Count == 0)
            {
                if (_monitorCanvas != null) _monitorCanvas.Children.Clear();
                return;
            }

            _monitorCanvas.Children.Clear();
            double cw = _monitorCanvas.ActualWidth;
            double ch = _monitorCanvas.ActualHeight;
            if (cw < 40 || ch < 40) return;

            int minX = _selected.Monitors.Min(m => m.X);
            int minY = _selected.Monitors.Min(m => m.Y);
            int maxX = _selected.Monitors.Max(m => m.X + Math.Max(1, m.Width));
            int maxY = _selected.Monitors.Max(m => m.Y + Math.Max(1, m.Height));

            double totalW = Math.Max(1, maxX - minX);
            double totalH = Math.Max(1, maxY - minY);
            double pad = 22;
            double scale = Math.Min((cw - pad * 2) / totalW, (ch - pad * 2) / totalH);

            double offsetX = (cw - totalW * scale) / 2.0;
            double offsetY = (ch - totalH * scale) / 2.0;

            int idx = 1;
            foreach (var m in _selected.Monitors)
            {
                double rx = offsetX + (m.X - minX) * scale;
                double ry = offsetY + (m.Y - minY) * scale;
                double rw = Math.Max(36, m.Width * scale);
                double rh = Math.Max(26, m.Height * scale);

                var box = new Border
                {
                    Width = rw,
                    Height = rh,
                    Background = m.IsPrimary ? SurfaceHoverBrush : SurfaceBrush,
                    BorderBrush = m.IsPrimary ? WhiteBrush : MutedBrush,
                    BorderThickness = new Thickness(m.IsPrimary ? 2 : 1),
                    CornerRadius = new CornerRadius(6)
                };

                var labelStack = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                labelStack.Children.Add(new TextBlock
                {
                    Text = m.IsPrimary ? string.Format("{0} · PRIMARY", idx) : idx.ToString(),
                    Foreground = WhiteBrush,
                    FontWeight = FontWeights.Bold,
                    FontSize = 11,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                labelStack.Children.Add(new TextBlock
                {
                    Text = string.Format("{0}×{1}", m.Width, m.Height),
                    Foreground = MutedBrush,
                    FontSize = 10,
                    HorizontalAlignment = HorizontalAlignment.Center
                });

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

        private string ShowNameDialog(string title, string initialValue)
        {
            var dlg = new Window
            {
                Title = title,
                Width = 380,
                Height = 200,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = BgBlack,
                Foreground = WhiteBrush,
                FontFamily = new FontFamily("Segoe UI")
            };

            var stack = new StackPanel { Margin = new Thickness(20) };
            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = WhiteBrush,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var input = new TextBox
            {
                Text = initialValue ?? "",
                Background = SurfaceBrush,
                Foreground = WhiteBrush,
                CaretBrush = WhiteBrush,
                BorderBrush = BorderBrushDim,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 14
            };
            stack.Children.Add(input);

            // Quick chips for Mom's / Dad's
            var chips = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            foreach (var suggestion in new[] { "Mom's House", "Dad's House" })
            {
                var chip = CreateSecondaryButton(suggestion);
                chip.Padding = new Thickness(10, 4, 10, 4);
                chip.FontSize = 11;
                chip.Margin = new Thickness(0, 0, 6, 0);
                string val = suggestion;
                chip.Click += (s, e) => { input.Text = val; input.CaretIndex = val.Length; };
                chips.Children.Add(chip);
            }
            stack.Children.Add(chips);

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0)
            };
            var cancelBtn = CreateSecondaryButton("Cancel");
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += (s, e) => { dlg.DialogResult = false; dlg.Close(); };

            var okBtn = CreatePrimaryButton("Save");
            okBtn.IsDefault = true;
            okBtn.Click += (s, e) => { dlg.DialogResult = true; dlg.Close(); };

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(okBtn);
            stack.Children.Add(btnRow);

            dlg.Content = stack;
            input.Focus();
            input.SelectAll();

            if (dlg.ShowDialog() == true)
                return (input.Text ?? "").Trim();
            return null;
        }

        private void PromptAndSaveNewPreset()
        {
            string defaultName = string.Format("Setup {0}", _presets.Count + 1);
            string name = ShowNameDialog("Save Current Layout", defaultName);
            if (string.IsNullOrWhiteSpace(name)) return;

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

            _presets.Insert(0, preset);
            _selected = preset;
            PresetStore.SaveAll(_presets);
            RenderPresetList();
            RenderDetail();
            RefreshLiveBadge();
            SetStatus(string.Format("Saved \"{0}\" ({1} monitors, {2} icons, {3} windows).",
                preset.Name, preset.Monitors.Count, preset.Icons.Count, preset.Windows.Count));
        }

        private void UpdateSelectedPreset()
        {
            if (_selected == null) return;
            _selected.Monitors = MonitorManager.CaptureCurrent();
            _selected.Icons = DesktopIconManager.CaptureCurrent();
            _selected.Windows = WindowLayoutManager.CaptureCurrent();
            _selected.UpdatedAt = DateTime.Now.ToString("MMM d, yyyy h:mm tt");
            PresetStore.SaveAll(_presets);
            RenderPresetList();
            RenderDetail();
            RefreshLiveBadge();
            SetStatus(string.Format("Updated \"{0}\" with current layout.", _selected.Name));
        }

        private void RenameSelectedPreset()
        {
            if (_selected == null) return;
            string name = ShowNameDialog("Rename Preset", _selected.Name);
            if (string.IsNullOrWhiteSpace(name)) return;
            _selected.Name = name;
            PresetStore.SaveAll(_presets);
            RenderPresetList();
            RenderDetail();
            SetStatus(string.Format("Renamed preset to \"{0}\".", _selected.Name));
        }

        private void DeleteSelectedPreset()
        {
            if (_selected == null) return;
            var res = MessageBox.Show(
                string.Format("Delete preset \"{0}\"?", _selected.Name),
                "Nexra Desk",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (res != MessageBoxResult.Yes) return;

            string deletedName = _selected.Name;
            _presets.RemoveAll(p => p.Id == _selected.Id);
            _selected = _presets.Count > 0 ? _presets[0] : null;
            PresetStore.SaveAll(_presets);
            RenderPresetList();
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

            RefreshLiveBadge();
            SetStatus(string.Format("Applied \"{0}\": {1}", _selected.Name, string.Join(", ", parts)));
        }
    }
}
