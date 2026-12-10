using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace ePostIt.Notes;

/// <summary>A small clickable circle showing one of the note background colours.</summary>
internal sealed class ColorDot : Control
{
    private static readonly Color RingColor = Color.FromArgb(150, 150, 150);
    private static readonly Color SelectedRingColor = Color.FromArgb(70, 70, 70);

    private bool _selected;

    public ColorDot(string colorName, Color dotColor)
    {
        ColorName = colorName;
        DotColor = dotColor;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        // Clicking a dot must not take the keyboard focus away from the text.
        SetStyle(ControlStyles.Selectable, false);
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    /// <summary>The name saved in the JSON file, e.g. "yellow".</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string ColorName { get; }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color DotColor { get; }

    /// <summary>Whether this is the note's current colour; drawn with a darker, thicker ring.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var ringWidth = _selected ? 2f : 1f;
        var inset = ringWidth / 2 + 0.5f;
        var circle = new RectangleF(inset, inset, Width - 2 * inset - 1, Height - 2 * inset - 1);

        using var fill = new SolidBrush(DotColor);
        using var ring = new Pen(_selected ? SelectedRingColor : RingColor, ringWidth);
        e.Graphics.FillEllipse(fill, circle);
        e.Graphics.DrawEllipse(ring, circle);
    }
}
