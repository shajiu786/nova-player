using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using Microsoft.Win32;
namespace Nova;

public partial class MainWindow : Window
{
    readonly LibVLC _vlc;
    readonly MediaPlayer _mp;
    readonly Store _store = new();
    readonly List<RendererItem> _devices = [];
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    RendererDiscoverer? _discovery;
    RendererItem? _device;
    List<string> _list = [];
    int _index, _ticks, _idle;
    bool _seeking, _full;
    string? Current => _list.Count > 0 ? _list[_index] : null;

    public MainWindow()
    {
        InitializeComponent();
        Core.Initialize();
        _vlc = new LibVLC();
        _mp = new MediaPlayer(_vlc) { EnableHardwareDecoding = true, EnableKeyInput = false, EnableMouseInput = false };

        Loaded += (_, _) =>
        {
            Video.MediaPlayer = _mp;
            Recent.ItemsSource = _store.Recent();
            StartDiscovery();
            var args = Environment.GetCommandLineArgs();
            if (args.Length > 1) Start([args[1]]);
        };
        PreviewKeyDown += OnKey;
        // The video overlay lives in its own window, so it needs the key handler too.
        Overlay.Loaded += (_, _) => { var w = GetWindow(Overlay); if (w != this) { w.PreviewKeyDown -= OnKey; w.PreviewKeyDown += OnKey; } };
        Overlay.Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] f) Start(f); };
        Overlay.MouseMove += (_, _) => { _idle = 0; Bar.Visibility = Visibility.Visible; };
        Overlay.MouseRightButtonUp += (_, _) => ShowMenu();
        Recent.MouseDoubleClick += (_, _) => { if (Recent.SelectedItem is string p) Start([p]); };
        Seek.PreviewMouseDown += (_, _) => _seeking = true;
        Seek.PreviewMouseUp += (_, _) => { if (_mp.Length > 0) _mp.Time = (long)(Seek.Value * _mp.Length); _seeking = false; };
        Volume.ValueChanged += (_, e) => _mp.Volume = (int)e.NewValue;
        _timer.Tick += Tick; _timer.Start();
        Closing += (_, _) => { Remember(); _timer.Stop(); _discovery?.Stop(); _mp.Stop(); _mp.Dispose(); _vlc.Dispose(); };
    }

    void Start(string[] files) { Remember(); _list = [.. files]; _index = 0; Play(_store.Position(files[0])); }

    void Play(long from)
    {
        if (Current is not { } path) return;
        using var media = new Media(_vlc, path, File.Exists(path) ? FromType.FromPath : FromType.FromLocation);
        if (from > 5000) media.AddOption($":start-time={from / 1000}");
        _mp.SetRenderer(_device);
        _mp.Play(media);
        _mp.Volume = (int)Volume.Value;
        Home.Visibility = Visibility.Collapsed;
        Title = $"{Path.GetFileName(path)} - NOVA Player";
    }

    void Remember()
    {
        if (Current is { } p && _mp.Time > 0) _store.Save(p, _mp.Length - _mp.Time < 10000 ? 0 : _mp.Time);
    }

    void Skip(int step)
    {
        if (_index + step < 0 || _index + step >= _list.Count) return;
        Remember(); _index += step; Play(_store.Position(_list[_index]));
    }

    void Tick(object? s, EventArgs e)
    {
        PlayButton.Content = _mp.IsPlaying ? "Pause" : "Play";
        static string T(long ms) => TimeSpan.FromMilliseconds(Math.Max(0, ms)).ToString(@"hh\:mm\:ss");
        Clock.Text = $"{T(_mp.Time)} / {T(_mp.Length)}";
        if (!_seeking && _mp.Length > 0) Seek.Value = (double)_mp.Time / _mp.Length;
        Status.Text = _device is null ? "" : $"Casting to {_device.Name}";
        if (++_ticks % 12 == 0 && _mp.IsPlaying) Remember();
        if (_full && ++_idle > 7) Bar.Visibility = Visibility.Collapsed;
        if (_mp.State == VLCState.Ended) Skip(1);
    }

    void StartDiscovery()
    {
        var found = _vlc.RendererList.FirstOrDefault();
        if (found.Name is null) return;
        _discovery = new RendererDiscoverer(_vlc, found.Name);
        _discovery.ItemAdded += (_, e) => Dispatcher.BeginInvoke(() => _devices.Add(e.RendererItem));
        _discovery.ItemDeleted += (_, e) => Dispatcher.BeginInvoke(() =>
        {
            _devices.RemoveAll(d => d.Name == e.RendererItem.Name);
            if (_device?.Name == e.RendererItem.Name) CastTo(null);
        });
        _discovery.Start();
    }

    void CastTo(RendererItem? device)
    {
        long at = _mp.Time;
        _mp.Stop();
        _device = device;
        Play(at);
    }

    static MenuItem Item(string text, Action act, bool check = false)
    {
        var m = new MenuItem { Header = text, IsChecked = check };
        m.Click += (_, _) => act();
        return m;
    }

    void Cast_Click(object s, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(Item("This computer", () => CastTo(null), _device is null));
        foreach (var d in _devices) menu.Items.Add(Item(d.Name, () => CastTo(d), _device?.Name == d.Name));
        if (_devices.Count == 0) menu.Items.Add(new MenuItem { Header = "No devices yet. Check that both are on the same Wi-Fi.", IsEnabled = false });
        menu.IsOpen = true;
    }

    void ShowMenu()
    {
        var menu = new ContextMenu();
        var speed = new MenuItem { Header = "Speed" };
        foreach (var r in new[] { .25f, .5f, 1f, 1.25f, 1.5f, 2f, 4f }) speed.Items.Add(Item($"{r}x", () => _mp.SetRate(r), _mp.Rate == r));
        var audio = new MenuItem { Header = "Audio track" };
        foreach (var t in _mp.AudioTrackDescription) audio.Items.Add(Item(t.Name, () => _mp.SetAudioTrack(t.Id), _mp.AudioTrack == t.Id));
        var subs = new MenuItem { Header = "Subtitles" };
        foreach (var t in _mp.SpuDescription) subs.Items.Add(Item(t.Name, () => _mp.SetSpu(t.Id), _mp.Spu == t.Id));
        subs.Items.Add(Item("Load subtitle file…", () =>
        {
            var d = new OpenFileDialog { Filter = "Subtitles|*.srt;*.ass;*.ssa;*.sub;*.vtt" };
            if (d.ShowDialog() == true) _mp.AddSlave(MediaSlaveType.Subtitle, new Uri(d.FileName).AbsoluteUri, true);
        }));
        subs.Items.Add(Item("Delay +0.5 s", () => _mp.SetSpuDelay(_mp.SpuDelay + 500_000)));
        subs.Items.Add(Item("Delay −0.5 s", () => _mp.SetSpuDelay(_mp.SpuDelay - 500_000)));
        foreach (var m in new[] { speed, audio, subs }) menu.Items.Add(m);
        menu.Items.Add(Item("Next frame", () => _mp.NextFrame()));
        menu.Items.Add(Item("Screenshot", Snapshot));
        menu.Items.Add(Item("Always on top", () => Topmost = !Topmost, Topmost));
        menu.IsOpen = true;
    }

    void Snapshot() => _mp.TakeSnapshot(0, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), $"nova-{DateTime.Now:yyyyMMdd-HHmmss}.png"), 0, 0);

    void Toggle() { if (_mp.IsPlaying) _mp.Pause(); else if (_mp.State == VLCState.Paused) _mp.Play(); else Play(0); }

    void Fullscreen(bool on)
    {
        _full = on; _idle = 0;
        WindowState = WindowState.Normal;
        WindowStyle = on ? WindowStyle.None : WindowStyle.SingleBorderWindow;
        if (on) WindowState = WindowState.Maximized;
        Bar.Visibility = Visibility.Visible;
    }

    void Open_Click(object s, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Multiselect = true, Filter = "Media|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.mpeg;*.mpg;*.ts;*.m4v;*.mp3;*.aac;*.flac;*.wav;*.ogg;*.wma;*.opus|All files|*.*" };
        if (d.ShowDialog() == true) Start(d.FileNames);
    }
    void Play_Click(object s, RoutedEventArgs e) => Toggle();
    void Prev_Click(object s, RoutedEventArgs e) => Skip(-1);
    void Next_Click(object s, RoutedEventArgs e) => Skip(1);
    void Full_Click(object s, RoutedEventArgs e) => Fullscreen(!_full);

    void OnKey(object s, KeyEventArgs e)
    {
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Space: Toggle(); break;
            case Key.F: Fullscreen(!_full); break;
            case Key.Escape: Fullscreen(false); break;
            case Key.O when Keyboard.Modifiers == ModifierKeys.Control: Open_Click(this, new()); break;
            case Key.Left: _mp.Time -= 10000; break;
            case Key.Right: _mp.Time += 10000; break;
            case Key.Up: Volume.Value += 5; break;
            case Key.Down: Volume.Value -= 5; break;
            case Key.M: _mp.Mute = !_mp.Mute; break;
            case Key.S: Snapshot(); break;
            case Key.N: Skip(1); break;
            case Key.P: Skip(-1); break;
            case Key.Add or Key.OemPlus: _mp.SetRate(Math.Min(4f, _mp.Rate + .25f)); break;
            case Key.Subtract or Key.OemMinus: _mp.SetRate(Math.Max(.25f, _mp.Rate - .25f)); break;
            default: e.Handled = false; break;
        }
    }
}
