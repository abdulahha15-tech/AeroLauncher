using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlueLauncher
{
    public class UpdatePrompt : Window
    {
        private readonly UpdateInfo _info;
        private readonly string _currentVersion;
        private ProgressBar _bar;
        private TextBlock _status;
        private Button _yesBtn, _noBtn;
        private bool _busy;
        private CancellationTokenSource _cts;

        public UpdatePrompt(UpdateInfo info, string currentVersion)
        {
            _info = info;
            _currentVersion = currentVersion ?? "";
            Title = "Обновить лаунчер?";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SizeToContent = SizeToContent.Height;
            Width = 500;
            FontFamily = new FontFamily("Segoe UI");
            Opacity = 0;
            Build();
        }

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);
            DoubleAnimation a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            Timeline.SetDesiredFrameRate(a, 60);
            BeginAnimation(OpacityProperty, a);
        }

        private void Build()
        {
            Border root = new Border();
            root.CornerRadius = new CornerRadius(22);
            root.Padding = new Thickness(24, 20, 24, 18);
            root.BorderThickness = new Thickness(1.5);
            root.BorderBrush = Palette.Brush("#CCFFFFFF");
            LinearGradientBrush bg = new LinearGradientBrush();
            bg.StartPoint = new Point(0, 0); bg.EndPoint = new Point(0, 1);
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xF5, 0xFB, 0xFF), 0));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xD3, 0xEA, 0xFF), 1));
            root.Background = bg;
            DropShadowEffect sh = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 6, Opacity = 0.28, Color = Color.FromRgb(0x0E, 0x3A, 0x66) };
            root.Effect = sh;
            root.MouseLeftButtonDown += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed) { try { DragMove(); } catch { } } };
            Content = root;

            StackPanel sp = new StackPanel();
            root.Child = sp;

            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel headLeft = new StackPanel { Orientation = Orientation.Horizontal };
            Border icon = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 12, 0) };
            LinearGradientBrush ib = new LinearGradientBrush();
            ib.GradientStops.Add(new GradientStop(Color.FromRgb(0x5F, 0xBE, 0xFF), 0));
            ib.GradientStops.Add(new GradientStop(Color.FromRgb(0x14, 0x4A, 0x9A), 0.55));
            icon.Background = ib;
            TextBlock arrow = new TextBlock { Text = "↑", Foreground = Brushes.White, FontSize = 22, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            icon.Child = arrow;
            headLeft.Children.Add(icon);
            StackPanel titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock title = new TextBlock { Text = "Обновить лаунчер?", Foreground = Palette.Brush("#12395C"), FontSize = 18, FontWeight = FontWeights.SemiBold };
            string subText = "Доступна новая версия " + (_info != null ? _info.Version : "") + (_currentVersion.Length > 0 ? "  ·  у вас " + _currentVersion : "");
            TextBlock sub = new TextBlock { Text = subText, Foreground = Palette.Brush("#3F6B8E"), FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0) };
            titles.Children.Add(title);
            titles.Children.Add(sub);
            headLeft.Children.Add(titles);
            head.Children.Add(headLeft);
            sp.Children.Add(head);

            Border notesCard = new Border { CornerRadius = new CornerRadius(13), Background = Palette.Brush("#80FFFFFF"), BorderBrush = Palette.Brush("#B3FFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 14, 0, 0) };
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 96 };
            string notes = _info != null && !string.IsNullOrWhiteSpace(_info.Notes) ? _info.Notes.Trim() : "В новой версии — исправления и улучшения лаунчера.\nЛаунчер закроется, установит обновление и откроется снова.";
            sv.Content = new TextBlock { Text = notes, Foreground = Palette.Brush("#12395C"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, LineHeight = 17 };
            notesCard.Child = sv;
            sp.Children.Add(notesCard);

            _bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 8, Margin = new Thickness(0, 14, 0, 0), Visibility = Visibility.Collapsed, Foreground = Palette.Brush("#2F7BD6"), Background = Palette.Brush("#33FFFFFF"), BorderThickness = new Thickness(0) };
            sp.Children.Add(_bar);

            _status = new TextBlock { Text = "Обновить сейчас? Если ответить «Нет» — предложим в следующий раз, а карточка обновления останется на главной.", Foreground = Palette.Brush("#3F6B8E"), FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), LineHeight = 15 };
            sp.Children.Add(_status);

            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            bool mandatory = _info != null && _info.Mandatory;
            _noBtn = MakeButton("Нет", 92, false);
            _noBtn.IsCancel = !mandatory;
            _noBtn.Click += (s, e) =>
            {
                if (_busy) return;
                if (mandatory)
                {
                    _status.Text = "Это обновление обязательное: без установки нельзя продолжить работу с лаунчером.";
                    SoundService.Error();
                    return;
                }
                DialogResult = false;
                Close();
            };
            _yesBtn = MakeButton("Да", 132, true);
            _yesBtn.IsDefault = true;
            _yesBtn.Margin = new Thickness(10, 0, 0, 0);
            _yesBtn.Click += async (s, e) => { await StartAsync(); };
            buttons.Children.Add(_noBtn);
            buttons.Children.Add(_yesBtn);
            sp.Children.Add(buttons);

            if (mandatory)
            {
                _status.Text = "Это обязательное обновление: без установки нельзя продолжить. Лаунчер закроется, установит обновление и откроется снова.";
                _noBtn.Visibility = Visibility.Collapsed;
                _yesBtn.Width = 220;
            }
        }

        private bool _finished;

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);
            if (_finished) return;
            if (_info != null && _info.Mandatory && !_allowClose)
            {
                e.Cancel = true;
                _status.Text = "Это обновление обязательное: установите его, чтобы продолжить.";
                return;
            }
        }

        private bool _allowClose;

        public void AllowCloseForce() { _allowClose = true; }

        private Button MakeButton(string text, double width, bool primary)
        {
            Button b = new Button { Content = text, Width = width, Height = 38, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, FocusVisualStyle = null };
            b.Template = BuildButtonTemplate(primary);
            if (primary) b.Foreground = Brushes.White; else b.Foreground = Palette.Brush("#124E7C");
            return b;
        }

        private static ControlTemplate BuildButtonTemplate(bool primary)
        {
            string xaml;
            if (primary)
                xaml = "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='Bd' CornerRadius='13' BorderThickness='1' BorderBrush='#66FFFFFF'><Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='#3F8FE8' Offset='0'/><GradientStop Color='#1450A8' Offset='0.55'/><GradientStop Color='#0F3C84' Offset='1'/></LinearGradientBrush></Border.Background><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.92'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.82'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='Bd' Property='Opacity' Value='0.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";
            else
                xaml = "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='Bd' CornerRadius='13' Background='#80FFFFFF' BorderThickness='1' BorderBrush='#99FFFFFF'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Bd' Property='Background' Value='#B3FFFFFF'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='Bd' Property='Opacity' Value='0.82'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='Bd' Property='Opacity' Value='0.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";
            using (MemoryStream ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xaml)))
                return (ControlTemplate)System.Windows.Markup.XamlReader.Load(ms);
        }

        private async Task StartAsync()
        {
            if (_busy || _info == null) return;
            string target = UpdateService.PreparedPath(_info);
            bool ready = false;
            try
            {
                if (!string.IsNullOrEmpty(_info.Sha256) && File.Exists(target))
                    ready = string.Equals(UpdateService.Sha256File(target), _info.Sha256, StringComparison.OrdinalIgnoreCase);
                else if (string.IsNullOrEmpty(_info.Sha256) && File.Exists(target) && _info.Size > 0)
                    ready = new FileInfo(target).Length == _info.Size;
            }
            catch { ready = false; }
            if (ready) { _busy = true; _finished = true; Finish(target, AssetsReadyPath()); return; }

            _busy = true;
            _yesBtn.IsEnabled = false;
            _noBtn.IsEnabled = false;
            _bar.Visibility = Visibility.Visible;
            _bar.Value = 0;
            _status.Text = "Подключение к серверу обновлений…";
            _cts = new CancellationTokenSource();
            DateTime started = DateTime.Now;
            Action<int> progress = pct =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _bar.Value = pct;
                    double sec = Math.Max(0.2, (DateTime.Now - started).TotalSeconds);
                    string speed = "";
                    if (_info.Size > 0)
                    {
                        double kb = _info.Size * (pct / 100.0) / 1024.0 / sec;
                        speed = "  ·  " + (kb >= 1024 ? (kb / 1024.0).ToString("0.0") + " МБ/с" : kb.ToString("0") + " КБ/с");
                    }
                    _status.Text = "Скачиваем обновление… " + pct + "%" + (_info.Size > 0 ? " из " + _info.SizeText : "") + speed;
                }));
            };
            try
            {
                await UpdateService.DownloadAsync(_info, target, _cts.Token, progress);
                string assetsTarget = null;
                if (_info.HasAssets)
                {
                    assetsTarget = UpdateService.PreparedAssetsPath(_info);
                    _status.Text = "Скачиваем интерфейс и ресурсы обновления…";
                    await UpdateService.DownloadAssetsAsync(_info, assetsTarget, _cts.Token, null);
                    if (!UpdateService.ValidateAssetsZip(assetsTarget))
                    {
                        try { File.Delete(assetsTarget); } catch { }
                        throw new InvalidOperationException("Архив обновления повреждён или не содержит интерфейс.");
                    }
                }
                _finished = true;
                Finish(target, assetsTarget);
            }
            catch (OperationCanceledException)
            {
                _busy = false;
                _yesBtn.IsEnabled = true;
                _noBtn.IsEnabled = !_info.Mandatory;
                _noBtn.Visibility = _info.Mandatory ? Visibility.Collapsed : Visibility.Visible;
                _bar.Visibility = Visibility.Collapsed;
                _status.Text = "Загрузка отменена. Можно попробовать позже.";
            }
            catch (Exception ex)
            {
                _busy = false;
                _yesBtn.IsEnabled = true;
                _yesBtn.Content = "Повторить";
                if (_info != null && _info.Mandatory)
                {
                    _status.Text = "Не удалось скачать обновление: " + ex.Message + "  Обновление обязательное — нажмите «Повторить».";
                }
                else
                {
                    _noBtn.IsEnabled = true;
                    _noBtn.Visibility = Visibility.Visible;
                    _status.Text = "Не удалось скачать обновление: " + ex.Message + "  Можно ответить «Нет» и обновиться позже.";
                }
                SoundService.Error();
            }
        }

        private string AssetsReadyPath()
        {
            if (_info == null || !_info.HasAssets) return null;
            string path = UpdateService.PreparedAssetsPath(_info);
            try
            {
                if (!File.Exists(path)) return null;
                if (_info.AssetsSize > 0 && new FileInfo(path).Length != _info.AssetsSize) return null;
                if (!string.IsNullOrEmpty(_info.AssetsSha256) && !string.Equals(UpdateService.Sha256File(path), _info.AssetsSha256, StringComparison.OrdinalIgnoreCase)) return null;
                return UpdateService.ValidateAssetsZip(path) ? path : null;
            }
            catch { return null; }
        }

        private void Finish(string target, string assetsZip)
        {
            _bar.Value = 100;
            _bar.Visibility = Visibility.Visible;
            _status.Text = "Загрузка завершена. Закрываем лаунчер и устанавливаем обновление…";
            string err;
            if (!UpdateService.ApplyAndRestart(target, assetsZip, out err))
            {
                _busy = false;
                _finished = false;
                _yesBtn.IsEnabled = true;
                _yesBtn.Content = "Повторить";
                if (_info != null && _info.Mandatory)
                {
                    _status.Text = "Не удалось установить обновление: " + (err ?? "неизвестная ошибка") + "  Нажмите «Повторить».";
                }
                else
                {
                    _noBtn.IsEnabled = true;
                    _noBtn.Visibility = Visibility.Visible;
                    _status.Text = "Не удалось установить обновление: " + (err ?? "неизвестная ошибка");
                }
                SoundService.Error();
                return;
            }
            SoundService.Success();
            _busy = false;
            _finished = true;
            _allowClose = true;
            try { DialogResult = true; } catch { }
            Close();
        }

        public static int RunPreview(string pngPath)
        {
            string errFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "aerolauncher-promptshot.log");
            int rc = 0;
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(errFile));
                string[] dbg = { "start" };
                if (dbg.Length == 0) return 0;
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                UpdatePrompt w = new UpdatePrompt(new UpdateInfo { Version = "1.0.1", Notes = "Что нового в 1.0.1:\n• Лаунчер сам предлагает обновление при запуске\n• Новости от разработчика и админ-панель\n• Звуки Windows Aero и плавные анимации", Size = 14200000 }, "1.0.0");
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = 60; w.Top = 60;
                w.Show();
                DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
                timer.Tick += (s, e) =>
                {
                    timer.Stop();
                    try
                    {
                        FrameworkElement root = w.Content as FrameworkElement;
                        root.UpdateLayout();
                        int pw = (int)Math.Ceiling(root.ActualWidth), ph = (int)Math.Ceiling(root.ActualHeight);
                        if (pw <= 0) pw = 500; if (ph <= 0) ph = 320;
                        RenderTargetBitmap rtb = new RenderTargetBitmap(pw + 40, ph + 40, 96, 96, PixelFormats.Pbgra32);
                        DrawingVisual dv = new DrawingVisual();
                        using (DrawingContext dc = dv.RenderOpen())
                        {
                            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, pw + 40, ph + 40));
                            VisualBrush vb = new VisualBrush(root);
                            dc.DrawRectangle(vb, null, new Rect(20, 20, pw, ph));
                        }
                        rtb.Render(dv);
                        PngBitmapEncoder enc = new PngBitmapEncoder();
                        enc.Frames.Add(BitmapFrame.Create(rtb));
                        using (FileStream fs = File.Create(pngPath)) enc.Save(fs);
                    }
                    catch { }
                    w.Close();
                    app.Shutdown(0);
                };
                timer.Start();
                int code = app.Run();
                return code;
            }
            catch (Exception ex)
            {
                try { System.IO.File.AppendAllText(errFile, ex.ToString() + "\r\n", System.Text.Encoding.UTF8); } catch { }
                return 1;
            }
        }
    }
}
