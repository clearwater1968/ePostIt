namespace ePostIt.Notes;

/// <summary>
/// A small grip in the note's bottom-right corner. Dragging it resizes the form,
/// within the form's MinimumSize and MaximumSize. The note has no border, so Windows
/// offers no resizing of its own.
/// </summary>
internal sealed class ResizeGrip : Control
{
    private static readonly Color DotColor = Color.FromArgb(120, 120, 120);

    /// <summary>Where the drag started (screen coordinates) and the form's size then.</summary>
    private (Point Mouse, Size FormSize)? _dragStart;

    /// <summary>Raised when a drag ends, so the new size can be saved.</summary>
    public event EventHandler? ResizeFinished;

    public ResizeGrip()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        // Grabbing the grip must not take the keyboard focus away from the text.
        SetStyle(ControlStyles.Selectable, false);
        Cursor = Cursors.SizeNWSE;
        // It sits on the foot of the textbox's scrollbar, so it takes the scrollbar's colour.
        BackColor = SystemColors.Control;
        TabStop = false;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || FindForm() is not Form form) return;
        _dragStart = (Cursor.Position, form.Size);
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragStart is not var (mouse, size) || FindForm() is not Form form) return;
        var now = Cursor.Position;
        // The form clamps this to its MinimumSize and MaximumSize.
        form.Size = new Size(size.Width + now.X - mouse.X, size.Height + now.Y - mouse.Y);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        EndDrag();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        EndDrag();
    }

    private void EndDrag()
    {
        if (_dragStart is null) return;
        _dragStart = null;
        Capture = false;
        ResizeFinished?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The usual grip pattern: a triangle of six dots pointing at the corner.</summary>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var dot = Math.Max(2, Width / 6);
        var step = dot * 2;
        using var brush = new SolidBrush(DotColor);
        for (var row = 0; row < 3; row++)
        {
            for (var col = 2 - row; col < 3; col++)
            {
                e.Graphics.FillRectangle(brush,
                    Width - (3 - col) * step + (step - dot) / 2 - 1,
                    Height - (3 - row) * step + (step - dot) / 2 - 1,
                    dot, dot);
            }
        }
    }
}
