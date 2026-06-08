using System.Drawing;

namespace Mp3Player;

public sealed class MainForm : Form
{
    private static readonly Color AppBack = Color.FromArgb(15, 18, 24);
    private static readonly Color Surface = Color.FromArgb(24, 28, 36);
    private static readonly Color SurfaceRaised = Color.FromArgb(31, 36, 46);
    private static readonly Color HeaderBack = Color.FromArgb(37, 43, 55);
    private static readonly Color Border = Color.FromArgb(57, 65, 82);
    private static readonly Color TextPrimary = Color.FromArgb(244, 247, 252);
    private static readonly Color TextSecondary = Color.FromArgb(158, 169, 188);
    private static readonly Color Accent = Color.FromArgb(30, 215, 96);
    private static readonly Color AccentDark = Color.FromArgb(22, 148, 72);
    private static readonly Color Danger = Color.FromArgb(239, 68, 68);
    private static readonly Color Selection = Color.FromArgb(45, 80, 64);

    private readonly AudioLibraryScanner _scanner = new();
    private readonly MciAudioPlayer _player = new();
    private readonly List<AudioTrack> _tracks = [];
    private readonly List<AudioTrack> _filteredTracks = [];
    private readonly List<AudioTrack> _queue = [];
    private readonly Random _random = new();
    private readonly System.Windows.Forms.Timer _playbackTimer = new();
    private readonly ToolTip _toolTip = new();

    private Button _scanButton = null!;
    private Button _cancelScanButton = null!;
    private Button _playFromSelectedButton = null!;
    private Button _clearQueueButton = null!;
    private Button _removeQueueButton = null!;
    private Button _previousButton = null!;
    private Button _playPauseButton = null!;
    private Button _stopButton = null!;
    private Button _nextButton = null!;
    private Button _shuffleToggleButton = null!;
    private Button _repeatButton = null!;
    private Label _statusLabel = null!;
    private Label _libraryCountLabel = null!;
    private Label _queueCountLabel = null!;
    private Label _currentTrackLabel = null!;
    private Label _currentFolderLabel = null!;
    private Label _elapsedLabel = null!;
    private Label _durationLabel = null!;
    private Label _volumeValueLabel = null!;
    private TextBox _searchTextBox = null!;
    private TrackBar _seekBar = null!;
    private TrackBar _volumeBar = null!;
    private ListView _libraryListView = null!;
    private ListView _queueListView = null!;

    private CancellationTokenSource? _scanCancellationTokenSource;
    private int _currentQueueIndex = -1;
    private RepeatMode _repeatMode = RepeatMode.None;
    private bool _shuffleEnabled;
    private bool _shouldAutoAdvance;
    private bool _isUpdatingSeekBar;
    private bool _isUserSeeking;
    private bool _resumeAfterSeek;
    private bool _isHandlingTrackEnd;
    private DateTime _lastPlaybackStartUtc = DateTime.MinValue;
    private TimeSpan _lastKnownPlaybackPosition = TimeSpan.Zero;
    private TimeSpan _lastKnownPlaybackDuration = TimeSpan.Zero;

    public MainForm()
    {
        Text = "MP3 Player";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1240, 860);
        Size = new Size(1420, 920);
        Font = new Font("Segoe UI", 10F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = AppBack;

        BuildLayout();
        WireEvents();
        UpdateRepeatButton();
        UpdateShuffleButton();

        _playbackTimer.Interval = 500;
        _playbackTimer.Tick += (_, _) => UpdatePlaybackState();
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await StartScanAsync();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _scanCancellationTokenSource?.Cancel();
        _playbackTimer.Stop();
        _player.Dispose();
        base.OnFormClosing(e);
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppBack,
            Padding = new Padding(14)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 300));
        Controls.Add(root);

        root.Controls.Add(BuildToolbar(), 0, 0);
        root.Controls.Add(BuildMainArea(), 0, 1);
        root.Controls.Add(BuildPlayerPanel(), 0, 2);
    }

    private Control BuildToolbar()
    {
        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = AppBack,
            Padding = new Padding(0, 0, 0, 12)
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 430));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 276));

        var titlePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
            BackColor = AppBack
        };
        titlePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        titlePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var title = new Label
        {
            Text = "MP3 Player",
            Dock = DockStyle.Fill,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI Semibold", 20F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _statusLabel = new Label
        {
            Text = "Готово",
            Dock = DockStyle.Fill,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 9.5F),
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        titlePanel.Controls.Add(title, 0, 0);
        titlePanel.Controls.Add(_statusLabel, 0, 1);

        var searchPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
            BackColor = AppBack,
            Padding = new Padding(10, 8, 18, 0)
        };
        searchPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        searchPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var searchLabel = new Label
        {
            Text = "Поиск по библиотеке",
            Dock = DockStyle.Fill,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 9F),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _searchTextBox = new TextBox
        {
            Dock = DockStyle.Fill,
            BackColor = SurfaceRaised,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "Название, папка, расширение",
            Margin = new Padding(0, 0, 0, 8)
        };

        searchPanel.Controls.Add(searchLabel, 0, 0);
        searchPanel.Controls.Add(_searchTextBox, 0, 1);

        var scanPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = true,
            BackColor = AppBack,
            Padding = new Padding(0, 42, 0, 0)
        };

        _scanButton = CreateButton("Сканировать", 132, AccentDark);
        _cancelScanButton = CreateButton("Отменить", 108, SurfaceRaised);
        _cancelScanButton.Enabled = false;
        scanPanel.Controls.Add(_scanButton);
        scanPanel.Controls.Add(_cancelScanButton);

        toolbar.Controls.Add(titlePanel, 0, 0);
        toolbar.Controls.Add(searchPanel, 1, 0);
        toolbar.Controls.Add(scanPanel, 2, 0);
        return toolbar;
    }

    private Control BuildMainArea()
    {
        var mainGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppBack,
            Margin = new Padding(0, 0, 0, 12)
        };
        mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
        mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));

        var libraryPanel = BuildLibraryPanel();
        var queuePanel = BuildQueuePanel();
        libraryPanel.Margin = new Padding(0, 0, 6, 0);
        queuePanel.Margin = new Padding(6, 0, 0, 0);

        mainGrid.Controls.Add(libraryPanel, 0, 0);
        mainGrid.Controls.Add(queuePanel, 1, 0);
        return mainGrid;
    }

    private Control BuildLibraryPanel()
    {
        var panel = CreateSectionPanel();
        panel.RowCount = 3;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = CreateHeader("Библиотека", out _libraryCountLabel);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            BackColor = Surface,
            Padding = new Padding(12, 4, 12, 0)
        };

        _playFromSelectedButton = CreateButton("Играть", 138, AccentDark);
        actions.Controls.Add(_playFromSelectedButton);

        _libraryListView = CreateListView();
        _libraryListView.VirtualMode = true;
        _libraryListView.Columns.Add("Трек", 300);
        _libraryListView.Columns.Add("Тип", 68);
        _libraryListView.Columns.Add("Папка", 520);
        _libraryListView.Resize += (_, _) => ResizeLibraryColumns();

        panel.Controls.Add(header, 0, 0);
        panel.Controls.Add(actions, 0, 1);
        panel.Controls.Add(_libraryListView, 0, 2);

        return panel;
    }

    private Control BuildQueuePanel()
    {
        var panel = CreateSectionPanel();
        panel.RowCount = 3;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = CreateHeader("Очередь", out _queueCountLabel);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            BackColor = Surface,
            Padding = new Padding(12, 4, 12, 0)
        };

        _removeQueueButton = CreateButton("Убрать", 96, SurfaceRaised);
        _clearQueueButton = CreateButton("Очистить", 104, Danger);
        actions.Controls.Add(_removeQueueButton);
        actions.Controls.Add(_clearQueueButton);

        _queueListView = CreateListView();
        _queueListView.VirtualMode = true;
        _queueListView.Columns.Add("#", 46);
        _queueListView.Columns.Add("Трек", 250);
        _queueListView.Columns.Add("Папка", 320);
        _queueListView.Resize += (_, _) => ResizeQueueColumns();

        panel.Controls.Add(header, 0, 0);
        panel.Controls.Add(actions, 0, 1);
        panel.Controls.Add(_queueListView, 0, 2);

        return panel;
    }

    private Control BuildPlayerPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Surface,
            Padding = new Padding(18, 16, 18, 16)
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var currentRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Surface
        };
        currentRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        currentRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _currentTrackLabel = new Label
        {
            AutoEllipsis = true,
            Dock = DockStyle.Fill,
            Text = "Трек не выбран",
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI Semibold", 12F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        _currentFolderLabel = new Label
        {
            AutoEllipsis = true,
            Dock = DockStyle.Fill,
            Text = "Выберите трек из списка",
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 9.5F),
            TextAlign = ContentAlignment.MiddleLeft
        };
        currentRow.Controls.Add(_currentTrackLabel, 0, 0);
        currentRow.Controls.Add(_currentFolderLabel, 0, 1);

        var seekRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Surface
        };
        seekRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));
        seekRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        seekRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));

        _elapsedLabel = CreateTimeLabel("00:00", ContentAlignment.MiddleLeft);
        _durationLabel = CreateTimeLabel("00:00", ContentAlignment.MiddleRight);
        _seekBar = new TrackBar
        {
            Dock = DockStyle.Fill,
            TickStyle = TickStyle.None,
            Minimum = 0,
            Maximum = 1,
            SmallChange = 1,
            LargeChange = 10,
            BackColor = Surface,
            Height = 44,
            Margin = new Padding(0, 6, 0, 0)
        };
        seekRow.Controls.Add(_elapsedLabel, 0, 0);
        seekRow.Controls.Add(_seekBar, 1, 0);
        seekRow.Controls.Add(_durationLabel, 2, 0);

        var transportRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Surface
        };
        transportRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        transportRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 292));
        transportRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        var transportPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Surface,
            Padding = new Padding(0, 8, 0, 0),
            Margin = new Padding(0)
        };
        _previousButton = CreateIconButton("<<", 48, SurfaceRaised);
        _playPauseButton = CreateIconButton("▶", 62, AccentDark);
        _stopButton = CreateIconButton("■", 48, SurfaceRaised);
        _nextButton = CreateIconButton(">>", 48, SurfaceRaised);
        transportPanel.Controls.Add(_previousButton);
        transportPanel.Controls.Add(_playPauseButton);
        transportPanel.Controls.Add(_stopButton);
        transportPanel.Controls.Add(_nextButton);

        transportRow.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Surface }, 0, 0);
        transportRow.Controls.Add(transportPanel, 1, 0);
        transportRow.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Surface }, 2, 0);

        var utilityRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Surface,
            Margin = new Padding(0)
        };
        utilityRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        utilityRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 590));

        var modePanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            BackColor = Surface,
            Padding = new Padding(0, 10, 18, 0),
            Margin = new Padding(0)
        };
        _shuffleToggleButton = CreateButton("Случайно", 146, SurfaceRaised);
        _repeatButton = CreateButton("Повтор: выкл", 164, SurfaceRaised);
        modePanel.Controls.Add(_shuffleToggleButton);
        modePanel.Controls.Add(_repeatButton);

        var volumePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Surface,
            Padding = new Padding(16, 10, 0, 0),
            Margin = new Padding(0)
        };
        volumePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        volumePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        volumePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));

        var volumeLabel = new Label
        {
            Text = "Громкость",
            Dock = DockStyle.Fill,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 9.5F),
            TextAlign = ContentAlignment.MiddleLeft
        };
        _volumeBar = new TrackBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = 80,
            TickStyle = TickStyle.None,
            Dock = DockStyle.Fill,
            BackColor = Surface,
            Height = 42,
            Margin = new Padding(0, 0, 8, 0)
        };
        _volumeValueLabel = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = TextPrimary,
            Text = "80%",
            TextAlign = ContentAlignment.MiddleRight
        };

        volumePanel.Controls.Add(volumeLabel, 0, 0);
        volumePanel.Controls.Add(_volumeBar, 1, 0);
        volumePanel.Controls.Add(_volumeValueLabel, 2, 0);

        utilityRow.Controls.Add(modePanel, 0, 0);
        utilityRow.Controls.Add(volumePanel, 1, 0);

        panel.Controls.Add(currentRow, 0, 0);
        panel.Controls.Add(seekRow, 0, 1);
        panel.Controls.Add(transportRow, 0, 2);
        panel.Controls.Add(utilityRow, 0, 3);

        _toolTip.SetToolTip(_previousButton, "Предыдущий трек");
        _toolTip.SetToolTip(_playPauseButton, "Пуск / пауза");
        _toolTip.SetToolTip(_stopButton, "Стоп");
        _toolTip.SetToolTip(_nextButton, "Следующий трек");
        _toolTip.SetToolTip(_shuffleToggleButton, "Случайный порядок воспроизведения");
        _toolTip.SetToolTip(_repeatButton, "Режим повтора");

        return panel;
    }

    private static TableLayoutPanel CreateSectionPanel()
    {
        return new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            BackColor = Surface,
            Padding = new Padding(0),
            Margin = new Padding(0)
        };
    }

    private static Control CreateHeader(string title, out Label countLabel)
    {
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Surface,
            Padding = new Padding(14, 6, 14, 8)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));

        var titleLabel = new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI Semibold", 15F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        countLabel = new Label
        {
            Text = "0 треков",
            Dock = DockStyle.Fill,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 9.5F),
            TextAlign = ContentAlignment.MiddleRight
        };

        header.Controls.Add(titleLabel, 0, 0);
        header.Controls.Add(countLabel, 1, 0);
        return header;
    }

    private static Label CreateTimeLabel(string text, ContentAlignment alignment)
    {
        return new Label
        {
            Text = text,
            TextAlign = alignment,
            Dock = DockStyle.Fill,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 9.5F)
        };
    }

    private Button CreateButton(string text, int width, Color backColor)
    {
        var button = new Button
        {
            Text = text,
            Width = width,
            Height = 34,
            Margin = new Padding(0, 0, 8, 4),
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };

        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Lighten(backColor, 18);
        button.FlatAppearance.MouseDownBackColor = Darken(backColor, 18);
        return button;
    }

    private Button CreateIconButton(string text, int size, Color backColor)
    {
        var button = CreateButton(text, size, backColor);
        button.Height = size;
        button.Font = new Font("Segoe UI Semibold", text.Length == 1 ? 18F : 12F, FontStyle.Bold);
        return button;
    }

    private ListView CreateListView()
    {
        var listView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            BorderStyle = BorderStyle.None,
            BackColor = Surface,
            ForeColor = TextPrimary,
            OwnerDraw = true
        };

        listView.DrawColumnHeader += DrawListColumnHeader;
        listView.DrawSubItem += DrawListSubItem;
        listView.DrawItem += (_, e) =>
        {
            if (listView.View != View.Details)
            {
                e.DrawDefault = true;
            }
        };

        return listView;
    }

    private void ResizeLibraryColumns()
    {
        if (_libraryListView.Columns.Count < 3 || _libraryListView.ClientSize.Width <= 0)
        {
            return;
        }

        var availableWidth = Math.Max(360, _libraryListView.ClientSize.Width - 8);
        const int typeWidth = 70;
        var trackWidth = ClampColumnWidth((int)(availableWidth * 0.42), 220, availableWidth - typeWidth - 180);
        var folderWidth = Math.Max(160, availableWidth - typeWidth - trackWidth);

        _libraryListView.Columns[0].Width = trackWidth;
        _libraryListView.Columns[1].Width = typeWidth;
        _libraryListView.Columns[2].Width = folderWidth;
    }

    private void ResizeQueueColumns()
    {
        if (_queueListView.Columns.Count < 3 || _queueListView.ClientSize.Width <= 0)
        {
            return;
        }

        var availableWidth = Math.Max(300, _queueListView.ClientSize.Width - 8);
        const int numberWidth = 46;
        var trackWidth = ClampColumnWidth((int)(availableWidth * 0.48), 150, availableWidth - numberWidth - 130);
        var folderWidth = Math.Max(120, availableWidth - numberWidth - trackWidth);

        _queueListView.Columns[0].Width = numberWidth;
        _queueListView.Columns[1].Width = trackWidth;
        _queueListView.Columns[2].Width = folderWidth;
    }

    private static int ClampColumnWidth(int preferred, int minimum, int maximum)
    {
        return Math.Clamp(preferred, minimum, Math.Max(minimum, maximum));
    }

    private static void DrawListColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        using var background = new SolidBrush(HeaderBack);
        e.Graphics.FillRectangle(background, e.Bounds);
        TextRenderer.DrawText(
            e.Graphics,
            e.Header?.Text ?? string.Empty,
            new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
            new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 14, e.Bounds.Height),
            TextSecondary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private void DrawListSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        var item = e.Item;
        var subItem = e.SubItem;

        if (item is null || subItem is null)
        {
            return;
        }

        var isSelected = item.Selected;
        var isQueue = ReferenceEquals(sender, _queueListView);
        var isCurrentQueueItem = isQueue && e.ItemIndex == _currentQueueIndex;
        var isOdd = e.ItemIndex % 2 == 1;
        var backgroundColor = isSelected
            ? Selection
            : isCurrentQueueItem
                ? Color.FromArgb(37, 66, 52)
                : isOdd
                    ? Color.FromArgb(27, 32, 41)
                    : Surface;
        var foregroundColor = isCurrentQueueItem ? Accent : TextPrimary;

        using var background = new SolidBrush(backgroundColor);
        e.Graphics.FillRectangle(background, e.Bounds);

        var textBounds = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 14, e.Bounds.Height);
        TextRenderer.DrawText(
            e.Graphics,
            subItem.Text,
            item.Font,
            textBounds,
            foregroundColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        using var line = new Pen(Border);
        e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private void WireEvents()
    {
        _scanButton.Click += async (_, _) => await StartScanAsync();
        _cancelScanButton.Click += (_, _) => _scanCancellationTokenSource?.Cancel();
        _searchTextBox.TextChanged += (_, _) => ApplyFilter();

        _libraryListView.RetrieveVirtualItem += (_, e) => e.Item = CreateLibraryItem(e.ItemIndex);
        _libraryListView.SelectedIndexChanged += (_, _) => PreviewQueueFromSelectedLibraryTrack();
        _libraryListView.DoubleClick += (_, _) => PlaySelectedLibraryTrack();

        _queueListView.RetrieveVirtualItem += (_, e) => e.Item = CreateQueueItem(e.ItemIndex);
        _queueListView.DoubleClick += (_, _) => PlaySelectedQueueTrack();

        _playFromSelectedButton.Click += (_, _) => PlaySelectedLibraryTrack();
        _removeQueueButton.Click += (_, _) => RemoveSelectedQueueTracks();
        _clearQueueButton.Click += (_, _) => ClearQueue();

        _previousButton.Click += (_, _) => PlayPreviousTrack();
        _playPauseButton.Click += (_, _) => TogglePlayback();
        _stopButton.Click += (_, _) => StopPlayback();
        _nextButton.Click += (_, _) => PlayNextTrack(autoAdvance: false);
        _shuffleToggleButton.Click += (_, _) => ToggleShufflePlayback();
        _repeatButton.Click += (_, _) => CycleRepeatMode();

        _volumeBar.ValueChanged += (_, _) =>
        {
            _player.Volume = _volumeBar.Value;
            _volumeValueLabel.Text = $"{_volumeBar.Value}%";
        };

        _seekBar.MouseDown += (_, _) => BeginSeek();
        _seekBar.MouseUp += (_, _) => CommitSeek();
        _seekBar.KeyDown += (_, _) => BeginSeek();
        _seekBar.KeyUp += (_, _) => CommitSeek();
        _seekBar.Scroll += (_, _) =>
        {
            if (_isUpdatingSeekBar)
            {
                return;
            }

            BeginSeek();
            _elapsedLabel.Text = FormatTime(TimeSpan.FromSeconds(_seekBar.Value));
        };
    }

    private async Task StartScanAsync()
    {
        if (_scanCancellationTokenSource is not null)
        {
            return;
        }

        _tracks.Clear();
        _filteredTracks.Clear();
        UpdateVirtualListSize(_libraryListView, 0);
        UpdateCounters();
        SetStatus($@"Сканирование {AudioLibraryScanner.GetUsersRoot()}...");

        _scanButton.Enabled = false;
        _cancelScanButton.Enabled = true;
        _scanCancellationTokenSource = new CancellationTokenSource();
        var cancellationTokenSource = _scanCancellationTokenSource;

        var foundProgress = new Progress<IReadOnlyList<AudioTrack>>(tracks =>
        {
            AddScannedTracks(tracks);
            SetStatus($"Найдено: {_tracks.Count}; показано: {_filteredTracks.Count}");
        });

        var scanProgress = new Progress<ScanProgress>(progress =>
        {
            if (progress.Completed)
            {
                SetStatus($"Готово. Найдено: {progress.FoundCount}; каталогов: {progress.ScannedDirectories}; пропущено: {progress.SkippedDirectories}");
                return;
            }

            SetStatus($"Найдено: {progress.FoundCount}; каталогов: {progress.ScannedDirectories}; пропущено: {progress.SkippedDirectories}; сейчас: {ShortenPath(progress.CurrentPath)}");
        });

        try
        {
            await _scanner.ScanAllAsync(foundProgress, scanProgress, cancellationTokenSource.Token);
            _tracks.Sort(CompareTracks);
            ApplyFilter();
        }
        catch (OperationCanceledException)
        {
            SetStatus($"Сканирование отменено. Найдено: {_tracks.Count}");
        }
        catch (Exception exception)
        {
            SetStatus("Ошибка сканирования.");
            MessageBox.Show(
                this,
                exception.Message,
                "Ошибка сканирования",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            if (_scanCancellationTokenSource == cancellationTokenSource)
            {
                _scanCancellationTokenSource.Dispose();
                _scanCancellationTokenSource = null;
                _scanButton.Enabled = true;
                _cancelScanButton.Enabled = false;
            }
        }
    }

    private void AddScannedTracks(IReadOnlyList<AudioTrack> tracks)
    {
        foreach (var track in tracks)
        {
            _tracks.Add(track);

            if (MatchesCurrentFilter(track))
            {
                _filteredTracks.Add(track);
            }
        }

        UpdateVirtualListSize(_libraryListView, _filteredTracks.Count);
        UpdateCounters();
    }

    private void ApplyFilter()
    {
        _filteredTracks.Clear();

        foreach (var track in _tracks)
        {
            if (MatchesCurrentFilter(track))
            {
                _filteredTracks.Add(track);
            }
        }

        UpdateVirtualListSize(_libraryListView, _filteredTracks.Count);
        UpdateCounters();
        SetStatus($"Найдено: {_tracks.Count}; показано: {_filteredTracks.Count}");
    }

    private bool MatchesCurrentFilter(AudioTrack track)
    {
        var query = _searchTextBox.Text.Trim();

        if (query.Length == 0)
        {
            return true;
        }

        return track.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
            || track.FileName.Contains(query, StringComparison.OrdinalIgnoreCase)
            || track.Folder.Contains(query, StringComparison.OrdinalIgnoreCase)
            || track.Extension.Contains(query, StringComparison.OrdinalIgnoreCase)
            || track.FilePath.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private ListViewItem CreateLibraryItem(int index)
    {
        if (index < 0 || index >= _filteredTracks.Count)
        {
            return new ListViewItem();
        }

        var track = _filteredTracks[index];
        var item = new ListViewItem(track.Title);
        item.SubItems.Add(track.Extension);
        item.SubItems.Add(track.Folder);
        return item;
    }

    private ListViewItem CreateQueueItem(int index)
    {
        if (index < 0 || index >= _queue.Count)
        {
            return new ListViewItem();
        }

        var track = _queue[index];
        var item = new ListViewItem((index + 1).ToString());
        item.SubItems.Add(track.Title);
        item.SubItems.Add(track.Folder);

        if (index == _currentQueueIndex)
        {
            item.Font = new Font(Font, FontStyle.Bold);
        }

        return item;
    }

    private int GetSelectedLibraryIndex()
    {
        return _libraryListView.SelectedIndices.Count == 0 ? -1 : _libraryListView.SelectedIndices[0];
    }

    private AudioTrack? GetSelectedLibraryTrack()
    {
        var selectedIndex = GetSelectedLibraryIndex();
        return selectedIndex >= 0 && selectedIndex < _filteredTracks.Count
            ? _filteredTracks[selectedIndex]
            : null;
    }

    private void PlaySelectedLibraryTrack()
    {
        var selectedIndex = GetSelectedLibraryIndex();

        if (selectedIndex < 0 && _filteredTracks.Count > 0)
        {
            selectedIndex = 0;
        }

        if (selectedIndex < 0)
        {
            SetStatus("В списке нет треков для воспроизведения.");
            return;
        }

        BuildQueueFromLibraryIndex(selectedIndex, resetPlayer: true);
        PlayQueueIndex(0);
    }

    private void PreviewQueueFromSelectedLibraryTrack()
    {
        var selectedIndex = GetSelectedLibraryIndex();

        if (selectedIndex < 0)
        {
            return;
        }

        var wasOpen = _player.IsOpen;
        var wasPlaying = IsPlayerPlaying();

        BuildQueueFromLibraryIndex(selectedIndex, resetPlayer: wasOpen);

        if (!wasOpen)
        {
            return;
        }

        PlayQueueIndex(0);

        if (!wasPlaying)
        {
            _player.Pause();
            _shouldAutoAdvance = false;
            _playPauseButton.Text = "▶";
        }
    }

    private void BuildQueueFromLibraryIndex(int libraryIndex, bool resetPlayer)
    {
        if (libraryIndex < 0 || libraryIndex >= _filteredTracks.Count)
        {
            return;
        }

        if (resetPlayer)
        {
            StopPlayback(closePlayer: true);
        }

        BuildQueueAroundTrack(_filteredTracks[libraryIndex], _filteredTracks, useShuffle: _shuffleEnabled);
        SetStatus($"Очередь построена от выбранного трека: {_queue.Count}");
    }

    private void BuildQueueAroundTrack(AudioTrack anchorTrack, IReadOnlyList<AudioTrack> sourceTracks, bool useShuffle)
    {
        var anchorIndex = sourceTracks is List<AudioTrack> sourceList
            ? sourceList.IndexOf(anchorTrack)
            : sourceTracks.ToList().IndexOf(anchorTrack);
        var remainingTracks = new List<AudioTrack>();

        if (anchorIndex >= 0)
        {
            for (var index = anchorIndex + 1; index < sourceTracks.Count; index++)
            {
                remainingTracks.Add(sourceTracks[index]);
            }

            for (var index = 0; index < anchorIndex; index++)
            {
                remainingTracks.Add(sourceTracks[index]);
            }
        }
        else
        {
            remainingTracks.AddRange(sourceTracks.Where(track => track != anchorTrack));
        }

        if (useShuffle)
        {
            ShuffleTracks(remainingTracks);
        }

        _queue.Clear();
        _queue.Add(anchorTrack);
        _queue.AddRange(remainingTracks);
        _currentQueueIndex = 0;
        RefreshQueueList();
    }

    private void PlaySelectedQueueTrack()
    {
        if (_queueListView.SelectedIndices.Count == 0)
        {
            return;
        }

        PlayQueueIndex(_queueListView.SelectedIndices[0]);
    }

    private AudioTrack? GetQueueAnchorTrack()
    {
        if (_player.IsOpen && _currentQueueIndex >= 0 && _currentQueueIndex < _queue.Count)
        {
            return _queue[_currentQueueIndex];
        }

        var selectedTrack = GetSelectedLibraryTrack();

        if (selectedTrack is not null)
        {
            return selectedTrack;
        }

        if (_currentQueueIndex >= 0 && _currentQueueIndex < _queue.Count)
        {
            return _queue[_currentQueueIndex];
        }

        return _queue.Count > 0
            ? _queue[0]
            : _filteredTracks.FirstOrDefault();
    }

    private IReadOnlyList<AudioTrack> GetQueueSourceTracks()
    {
        return _filteredTracks.Count > 0 ? _filteredTracks : _queue;
    }

    private void ShuffleTracks(IList<AudioTrack> tracks)
    {
        if (tracks.Count < 2)
        {
            return;
        }

        var originalOrder = tracks.ToArray();

        for (var i = tracks.Count - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (tracks[i], tracks[j]) = (tracks[j], tracks[i]);
        }

        if (!tracks.SequenceEqual(originalOrder))
        {
            return;
        }

        var firstTrack = tracks[0];

        for (var i = 0; i < tracks.Count - 1; i++)
        {
            tracks[i] = tracks[i + 1];
        }

        tracks[^1] = firstTrack;
    }

    private void RemoveSelectedQueueTracks()
    {
        if (_queueListView.SelectedIndices.Count == 0)
        {
            SetStatus("Выберите трек в очереди.");
            return;
        }

        var selectedIndexes = _queueListView.SelectedIndices.Cast<int>().OrderByDescending(index => index).ToArray();
        var removedCurrentTrack = selectedIndexes.Contains(_currentQueueIndex);

        foreach (var index in selectedIndexes)
        {
            if (index < 0 || index >= _queue.Count)
            {
                continue;
            }

            _queue.RemoveAt(index);

            if (index < _currentQueueIndex)
            {
                _currentQueueIndex--;
            }
        }

        if (removedCurrentTrack)
        {
            StopPlayback(closePlayer: true);
            _currentQueueIndex = _queue.Count > 0 ? Math.Min(selectedIndexes[^1], _queue.Count - 1) : -1;
        }
        else if (_queue.Count == 0)
        {
            _currentQueueIndex = -1;
        }

        RefreshQueueList();
        SetStatus($"Удалено из очереди: {selectedIndexes.Length}");
    }

    private void ClearQueue()
    {
        StopPlayback(closePlayer: true);
        _queue.Clear();
        _currentQueueIndex = -1;
        RefreshQueueList();
        SetStatus("Очередь очищена.");
    }

    private void TogglePlayback()
    {
        if (!_player.IsOpen)
        {
            if (_queue.Count == 0)
            {
                var selectedIndex = GetSelectedLibraryIndex();
                BuildQueueFromLibraryIndex(selectedIndex >= 0 ? selectedIndex : 0, resetPlayer: false);
            }

            if (_queue.Count == 0)
            {
                SetStatus("Нет треков для воспроизведения.");
                return;
            }

            PlayQueueIndex(Math.Max(_currentQueueIndex, 0));
            return;
        }

        try
        {
            if (_player.GetState() == PlaybackState.Playing)
            {
                _player.Pause();
                _shouldAutoAdvance = false;
                _playPauseButton.Text = "▶";
            }
            else
            {
                _player.Resume();
                _shouldAutoAdvance = true;
                _playPauseButton.Text = "❚❚";
                _playbackTimer.Start();
            }
        }
        catch (Exception exception)
        {
            ShowPlaybackError(exception);
        }
    }

    private void PlayPreviousTrack()
    {
        if (_queue.Count == 0)
        {
            return;
        }

        var previousIndex = _currentQueueIndex <= 0
            ? (_repeatMode == RepeatMode.All ? _queue.Count - 1 : 0)
            : _currentQueueIndex - 1;

        PlayQueueIndex(previousIndex);
    }

    private void PlayNextTrack(bool autoAdvance)
    {
        if (_queue.Count == 0)
        {
            StopPlayback();
            return;
        }

        if (autoAdvance && _repeatMode == RepeatMode.One && _currentQueueIndex >= 0)
        {
            RepeatCurrentTrack();
            return;
        }

        var nextIndex = GetNextQueueIndex();

        if (nextIndex < 0)
        {
            StopAtQueueEnd();
            return;
        }

        PlayQueueIndex(nextIndex);
    }

    private int GetNextQueueIndex()
    {
        if (_queue.Count == 0)
        {
            return -1;
        }

        var candidate = _currentQueueIndex < 0 ? 0 : _currentQueueIndex + 1;

        if (candidate < _queue.Count)
        {
            return candidate;
        }

        return _repeatMode == RepeatMode.All ? 0 : -1;
    }

    private void PlayQueueIndex(int index)
    {
        if (index < 0 || index >= _queue.Count)
        {
            return;
        }

        var track = _queue[index];

        try
        {
            _player.Open(track.FilePath);
            _player.Play();

            _currentQueueIndex = index;
            _shouldAutoAdvance = true;
            _lastPlaybackStartUtc = DateTime.UtcNow;
            _lastKnownPlaybackPosition = TimeSpan.Zero;
            _lastKnownPlaybackDuration = TimeSpan.Zero;
            _playPauseButton.Text = "❚❚";
            _currentTrackLabel.Text = track.Title;
            _currentFolderLabel.Text = track.Folder;
            _elapsedLabel.Text = "00:00";
            _durationLabel.Text = FormatTime(_player.GetDuration());

            RefreshQueueList();
            _playbackTimer.Start();
            UpdatePlaybackState();
        }
        catch (Exception exception)
        {
            _shouldAutoAdvance = false;
            ShowPlaybackError(exception);
        }
    }

    private void RepeatCurrentTrack()
    {
        if (!_player.IsOpen || _currentQueueIndex < 0 || _currentQueueIndex >= _queue.Count)
        {
            return;
        }

        try
        {
            _player.Seek(TimeSpan.Zero, playAfterSeek: true);
            _shouldAutoAdvance = true;
            _lastPlaybackStartUtc = DateTime.UtcNow;
            _lastKnownPlaybackPosition = TimeSpan.Zero;
            _playPauseButton.Text = "❚❚";
            _elapsedLabel.Text = "00:00";
            UpdatePlaybackState();
        }
        catch (Exception exception)
        {
            ShowPlaybackError(exception);
        }
    }

    private void StopPlayback(bool closePlayer = false)
    {
        _shouldAutoAdvance = false;
        _player.Stop();
        _playbackTimer.Stop();
        _playPauseButton.Text = "▶";
        _elapsedLabel.Text = "00:00";
        _seekBar.Value = 0;
        _lastKnownPlaybackPosition = TimeSpan.Zero;
        _lastKnownPlaybackDuration = TimeSpan.Zero;

        if (closePlayer)
        {
            _player.Close();
            _currentTrackLabel.Text = "Трек не выбран";
            _currentFolderLabel.Text = "Выберите трек из списка";
            _durationLabel.Text = "00:00";
        }
    }

    private void StopAtQueueEnd()
    {
        _shouldAutoAdvance = false;
        _player.Stop();
        _playPauseButton.Text = "▶";
        _lastKnownPlaybackPosition = TimeSpan.Zero;
        _lastKnownPlaybackDuration = TimeSpan.Zero;
        SetStatus("Очередь закончилась.");
    }

    private void BeginSeek()
    {
        if (_isUpdatingSeekBar || !_player.IsOpen)
        {
            return;
        }

        if (!_isUserSeeking)
        {
            _resumeAfterSeek = _player.GetState() == PlaybackState.Playing;
        }

        _isUserSeeking = true;
    }

    private void CommitSeek()
    {
        if (_isUpdatingSeekBar || !_isUserSeeking || !_player.IsOpen)
        {
            return;
        }

        try
        {
            _player.Seek(TimeSpan.FromSeconds(_seekBar.Value), _resumeAfterSeek);
            _shouldAutoAdvance = _resumeAfterSeek;
        }
        catch (Exception exception)
        {
            ShowPlaybackError(exception);
        }
        finally
        {
            _isUserSeeking = false;
        }
    }

    private void UpdatePlaybackState()
    {
        if (!_player.IsOpen || _isUserSeeking)
        {
            return;
        }

        PlaybackState state;
        TimeSpan duration;
        TimeSpan position;

        try
        {
            state = _player.GetState();
            duration = _player.GetDuration();
            position = _player.GetPosition();
        }
        catch
        {
            return;
        }

        if (_shouldAutoAdvance && ShouldAutoAdvance(state, position, duration))
        {
            HandleTrackEnded();
            return;
        }

        RememberPlaybackProgress(state, position, duration);

        _playPauseButton.Text = state == PlaybackState.Playing ? "❚❚" : "▶";
        _durationLabel.Text = FormatTime(duration);
        _elapsedLabel.Text = FormatTime(position);
        UpdateSeekBar(position, duration);
    }

    private bool IsPlayerPlaying()
    {
        try
        {
            return _player.IsOpen && _player.GetState() == PlaybackState.Playing;
        }
        catch
        {
            return false;
        }
    }

    private bool ShouldAutoAdvance(PlaybackState state, TimeSpan position, TimeSpan duration)
    {
        if (state == PlaybackState.Ended)
        {
            return true;
        }

        if (state != PlaybackState.Stopped || DateTime.UtcNow - _lastPlaybackStartUtc < TimeSpan.FromSeconds(2))
        {
            return false;
        }

        return IsNearTrackEnd(position, duration)
            || IsNearTrackEnd(_lastKnownPlaybackPosition, _lastKnownPlaybackDuration);
    }

    private void RememberPlaybackProgress(PlaybackState state, TimeSpan position, TimeSpan duration)
    {
        if (duration > TimeSpan.Zero)
        {
            _lastKnownPlaybackDuration = duration;
        }

        if (state is PlaybackState.Playing or PlaybackState.Paused || position > TimeSpan.Zero)
        {
            _lastKnownPlaybackPosition = position;
        }
    }

    private static bool IsNearTrackEnd(TimeSpan position, TimeSpan duration)
    {
        return duration > TimeSpan.Zero && position >= duration - TimeSpan.FromSeconds(1);
    }

    private void HandleTrackEnded()
    {
        if (_isHandlingTrackEnd)
        {
            return;
        }

        _isHandlingTrackEnd = true;

        try
        {
            PlayNextTrack(autoAdvance: true);
        }
        finally
        {
            _isHandlingTrackEnd = false;
        }
    }

    private void UpdateSeekBar(TimeSpan position, TimeSpan duration)
    {
        var maximum = Math.Max(1, (int)Math.Min(int.MaxValue, Math.Ceiling(duration.TotalSeconds)));
        var value = Math.Clamp((int)Math.Round(position.TotalSeconds), 0, maximum);

        _isUpdatingSeekBar = true;
        try
        {
            if (_seekBar.Maximum != maximum)
            {
                _seekBar.Maximum = maximum;
            }

            _seekBar.Value = value;
        }
        finally
        {
            _isUpdatingSeekBar = false;
        }
    }

    private void ToggleShufflePlayback()
    {
        _shuffleEnabled = !_shuffleEnabled;

        var anchorTrack = GetQueueAnchorTrack();

        if (anchorTrack is not null)
        {
            BuildQueueAroundTrack(anchorTrack, GetQueueSourceTracks(), useShuffle: _shuffleEnabled);
            SetStatus(_shuffleEnabled
                ? "Случайная очередь построена."
                : "Очередь восстановлена по порядку.");
        }

        UpdateShuffleButton();
    }

    private void CycleRepeatMode()
    {
        _repeatMode = _repeatMode switch
        {
            RepeatMode.None => RepeatMode.One,
            RepeatMode.One => RepeatMode.All,
            _ => RepeatMode.None
        };

        UpdateRepeatButton();
    }

    private void RefreshQueueList()
    {
        UpdateVirtualListSize(_queueListView, _queue.Count);
        UpdateCounters();

        if (_currentQueueIndex >= 0 && _currentQueueIndex < _queue.Count)
        {
            _queueListView.SelectedIndices.Clear();
            _queueListView.SelectedIndices.Add(_currentQueueIndex);
            _queueListView.EnsureVisible(_currentQueueIndex);
        }

        _queueListView.Invalidate();
    }

    private void UpdateShuffleButton()
    {
        StyleButton(_shuffleToggleButton, _shuffleEnabled ? AccentDark : SurfaceRaised);
        _shuffleToggleButton.Text = _shuffleEnabled ? "Случайно: вкл" : "Случайно";
    }

    private void UpdateRepeatButton()
    {
        _repeatButton.Text = _repeatMode switch
        {
            RepeatMode.One => "Повтор: трек",
            RepeatMode.All => "Повтор: очередь",
            _ => "Повтор: выкл"
        };
        StyleButton(_repeatButton, _repeatMode == RepeatMode.None ? SurfaceRaised : AccentDark);
    }

    private void StyleButton(Button button, Color backColor)
    {
        button.BackColor = backColor;
        button.FlatAppearance.MouseOverBackColor = Lighten(backColor, 18);
        button.FlatAppearance.MouseDownBackColor = Darken(backColor, 18);
    }

    private void UpdateVirtualListSize(ListView listView, int size)
    {
        listView.BeginUpdate();
        try
        {
            if (listView.VirtualListSize != size)
            {
                listView.VirtualListSize = size;
            }
        }
        finally
        {
            listView.EndUpdate();
        }
    }

    private void UpdateCounters()
    {
        _libraryCountLabel.Text = $"{_filteredTracks.Count} треков";
        _queueCountLabel.Text = $"{_queue.Count} треков";
    }

    private void SetStatus(string text)
    {
        _statusLabel.Text = text;
    }

    private void ShowPlaybackError(Exception exception)
    {
        SetStatus("Ошибка воспроизведения.");
        MessageBox.Show(
            this,
            exception.Message,
            "Ошибка воспроизведения",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    private static int CompareTracks(AudioTrack left, AudioTrack right)
    {
        var titleComparison = StringComparer.OrdinalIgnoreCase.Compare(left.Title, right.Title);
        return titleComparison != 0
            ? titleComparison
            : StringComparer.OrdinalIgnoreCase.Compare(left.FilePath, right.FilePath);
    }

    private static Color Lighten(Color color, int amount)
    {
        return Color.FromArgb(
            Math.Min(255, color.R + amount),
            Math.Min(255, color.G + amount),
            Math.Min(255, color.B + amount));
    }

    private static Color Darken(Color color, int amount)
    {
        return Color.FromArgb(
            Math.Max(0, color.R - amount),
            Math.Max(0, color.G - amount),
            Math.Max(0, color.B - amount));
    }

    private static string ShortenPath(string path)
    {
        const int maxLength = 80;

        if (path.Length <= maxLength)
        {
            return path;
        }

        return "..." + path[^Math.Min(maxLength - 3, path.Length)..];
    }

    private static string FormatTime(TimeSpan time)
    {
        if (time.TotalHours >= 1)
        {
            return $"{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}";
        }

        return $"{time.Minutes:00}:{time.Seconds:00}";
    }

    private enum RepeatMode
    {
        None,
        One,
        All
    }
}
