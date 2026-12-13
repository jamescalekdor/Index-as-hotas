namespace IndexFlightStick;

sealed class ButtonTestForm : Form
{
    readonly FeedService _feed;
    readonly ConfigStore _store;
    readonly System.Windows.Forms.Timer _timer;
    readonly Label _summary = new() { AutoSize = true, MaximumSize = new Size(640, 0) };
    readonly TableLayoutPanel _table = new()
    {
        ColumnCount = 3,
        AutoSize = true,
        Dock = DockStyle.Top,
    };
    readonly List<Label> _seen = new();
    readonly List<Label> _sends = new();
    bool _built;

    public ButtonTestForm(FeedService feed, ConfigStore store)
    {
        _feed = feed;
        _store = store;
        Text = "Button test";
        Font = new Font("Segoe UI", 9F);
        BackColor = Color.FromArgb(244, 246, 248);
        ClientSize = new Size(560, 460);
        MinimumSize = new Size(480, 360);
        StartPosition = FormStartPosition.CenterScreen;

        var layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(16),
        };
        layout.Controls.Add(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(500, 0),
            Text = "Each row is one control on the Index. Seen is what this app reads. Sends is the vJoy button or keyboard key that control drives. A lit row is active now. Grip is not listed.",
        });
        layout.Controls.Add(_summary);
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        _table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        layout.Controls.Add(_table);
        Controls.Add(layout);

        _timer = new System.Windows.Forms.Timer { Interval = 50 };
        _timer.Tick += (_, _) => RefreshRows();
        _timer.Start();
        RefreshRows();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();
        base.OnFormClosed(e);
    }

    void RefreshRows()
    {
        var snap = _feed.Snapshot;
        var config = _store.Load();
        var rows = ButtonWatch.Rows(snap.Left, snap.Right, config);
        if (!_built || _seen.Count != rows.Count)
            Build(rows);

        var down = new List<string>();
        for (var i = 0; i < snap.Output.Buttons.Length; i++)
        {
            if (snap.Output.Buttons[i])
                down.Add((i + 1).ToString());
        }

        string sent = down.Count == 0 ? "none" : string.Join(", ", down);
        SetText(_summary, $"vJoy buttons down: {sent}.  {snap.InputPath}");
        for (var i = 0; i < rows.Count; i++)
        {
            SetText(_seen[i], rows[i].Seen);
            SetText(_sends[i], rows[i].Sends);
            var color = rows[i].On ? Color.FromArgb(186, 222, 176) : Color.FromArgb(230, 232, 236);
            if (_seen[i].BackColor != color)
                _seen[i].BackColor = color;
        }
    }

    void Build(IReadOnlyList<ButtonWatch.Row> rows)
    {
        _table.SuspendLayout();
        _table.Controls.Clear();
        _table.RowStyles.Clear();
        _table.RowCount = rows.Count + 1;
        _seen.Clear();
        _sends.Clear();
        HeaderCell("Control", 0);
        HeaderCell("Seen", 1);
        HeaderCell("Sends", 2);
        for (var i = 0; i < rows.Count; i++)
        {
            _table.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            _table.Controls.Add(Cell(rows[i].Control, false), 0, i + 1);
            var seen = Cell(rows[i].Seen, true);
            var sends = Cell(rows[i].Sends, false);
            _seen.Add(seen);
            _sends.Add(sends);
            _table.Controls.Add(seen, 1, i + 1);
            _table.Controls.Add(sends, 2, i + 1);
        }

        _table.ResumeLayout();
        _built = true;
    }

    void HeaderCell(string text, int column)
    {
        _table.Controls.Add(new Label
        {
            Text = text,
            AutoSize = false,
            Width = column == 0 ? 160 : column == 1 ? 80 : 210,
            Height = 22,
            Font = new Font(Font, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
        }, column, 0);
    }

    static Label Cell(string text, bool fill)
    {
        return new Label
        {
            Text = text,
            AutoSize = false,
            Width = fill ? 80 : 200,
            Height = 24,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(4, 0, 0, 0),
            Margin = new Padding(0, 2, 8, 2),
            BackColor = fill ? Color.FromArgb(230, 232, 236) : Color.Transparent,
        };
    }

    static void SetText(Label label, string text)
    {
        if (label.Text != text)
            label.Text = text;
    }
}
