namespace IndexFlightStick;

sealed class AxisMeter : Control
{
    public AxisMeter()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Height = 16;
        Width = 220;
    }

    public double Value { get; set; } = 0.5;
    public bool Unipolar { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var rect = ClientRectangle;
        g.Clear(Color.White);
        using var border = new Pen(Color.FromArgb(170, 178, 188));
        g.DrawRectangle(border, 0, 0, rect.Width - 1, rect.Height - 1);
        double unit = Math.Clamp(Value, 0, 1);
        using var fill = new SolidBrush(Color.FromArgb(32, 102, 176));
        if (Unipolar)
        {
            int width = (int)((rect.Width - 2) * unit);
            if (width > 0)
                g.FillRectangle(fill, 1, 1, width, rect.Height - 2);
            return;
        }

        int mid = rect.Width / 2;
        int end = 1 + (int)((rect.Width - 2) * unit);
        int left = Math.Min(mid, end);
        int right = Math.Max(mid, end);
        g.FillRectangle(fill, left, 1, Math.Max(1, right - left), rect.Height - 2);
        using var center = new Pen(Color.FromArgb(70, 78, 88));
        g.DrawLine(center, mid, 1, mid, rect.Height - 2);
    }
}
