using System.Runtime.InteropServices;

namespace ePostIt.Notes;

/// <summary>
/// The note's editable textbox. A left-press is held back until we know what it is:
/// dragging moves the whole form, a plain click is passed on so the caret lands
/// where you clicked. Hold Shift to select text with the mouse instead of moving.
/// Double-click (select a word) and keyboard editing work as usual.
/// </summary>
internal sealed class NoteTextBox : TextBox
{
    private const int WM_MOUSEMOVE = 0x0200;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_CAPTURECHANGED = 0x0215;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int HTCAPTION = 0x2;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    /// <summary>The held-back button-down, while we wait to see if it's a click or a drag.</summary>
    private Message? _pendingPress;

    /// <summary>
    /// How long the button must be held, without dragging, before the move cursor
    /// shows. A quick click to place the caret then doesn't flash the move cursor.
    /// </summary>
    private const int MoveCursorDelayMs = 200;

    private readonly System.Windows.Forms.Timer _moveCursorTimer = new() { Interval = MoveCursorDelayMs };

    public NoteTextBox()
    {
        _moveCursorTimer.Tick += (_, _) =>
        {
            _moveCursorTimer.Stop();
            // Still held: while we hold the capture, Windows doesn't reset the cursor
            // as the mouse moves.
            if (_pendingPress is not null) Cursor.Current = Cursors.SizeAll;
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _moveCursorTimer.Dispose();
        base.Dispose(disposing);
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_LBUTTONDOWN when (ModifierKeys & Keys.Shift) == 0:
                _pendingPress = m;
                Capture = true;
                _moveCursorTimer.Start();
                return;

            case WM_MOUSEMOVE when _pendingPress is Message press:
                if (MovedPastDragThreshold(press.LParam, m.LParam))
                {
                    _moveCursorTimer.Stop();
                    _pendingPress = null;
                    Capture = false;
                    // Let Windows move the form as if its (hidden) title bar was dragged.
                    if (FindForm() is Form form)
                    {
                        // The move loop holds the mouse capture, so this cursor stays
                        // until the drag ends; then the textbox's I-beam comes back.
                        Cursor.Current = Cursors.SizeAll;
                        SendMessage(form.Handle, WM_NCLBUTTONDOWN, HTCAPTION, IntPtr.Zero);
                    }
                }
                return;

            case WM_LBUTTONUP when _pendingPress is Message heldPress:
                // It was a click: replay the press, then the release, so the textbox
                // focuses and places the caret exactly as it normally would.
                _moveCursorTimer.Stop();
                _pendingPress = null;
                Capture = false;
                Cursor.Current = Cursor;
                base.WndProc(ref heldPress);
                break;

            case WM_CAPTURECHANGED when _pendingPress is not null:
                // The press was cut short (e.g. another window took the mouse).
                _moveCursorTimer.Stop();
                _pendingPress = null;
                Cursor.Current = Cursor;
                break;
        }

        base.WndProc(ref m);
    }

    private static bool MovedPastDragThreshold(IntPtr from, IntPtr to)
    {
        var a = PointFromLParam(from);
        var b = PointFromLParam(to);
        var dragSize = SystemInformation.DragSize;
        return Math.Abs(b.X - a.X) > dragSize.Width / 2 || Math.Abs(b.Y - a.Y) > dragSize.Height / 2;
    }

    private static Point PointFromLParam(IntPtr lParam)
    {
        var value = lParam.ToInt64();
        return new Point((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF));
    }
}
