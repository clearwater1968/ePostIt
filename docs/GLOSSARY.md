# ePostIt

ePostIt keeps sticky notes on the Windows desktop. It runs from the system tray, and the notes are shown together when you call them up and hidden again when you go back to other work.

## Language

**Note**:
A single sticky note on the desktop, with a message, a place on the screen, a size and a color.
_Avoid_: Form, post-it, sticky, window

**Message**:
The words written on a note.
_Avoid_: Text, content, body

**Location**:
Where a note belongs on the desktop, given by its top-left corner. A note whose location is off every screen is shown on the nearest one, but keeps its location.
_Avoid_: Position, coordinates

**Size**:
How wide and tall a note is.
_Avoid_: Dimensions

**Color**:
A note's background color, chosen by name from the palette. A note with no color is yellow.
_Avoid_: Background, theme

**Palette**:
The set of colors a note can have. For now it is fixed (yellow, green, blue); later the user may be able to set it.

**Shown / Hidden**:
The two states of the notes. Today all notes are shown or hidden together; a single note may be shown on its own in the future.
_Avoid_: Loaded/unloaded, opened/closed

**Leaving ePostIt**:
Switching to a window of another application, which hides the notes. Clicking the taskbar, the tray or another note does not count.
_Avoid_: Losing focus, deactivating

**Delete**:
Removing a note. The note goes to the Windows Recycle Bin, so it can be restored from there.

**Note file**:
Where one note is stored. Users don't work with note files directly; they only see notes.

## Alarms _(planned)_

**Alarm**:
A moment set on a note at which that note alone is shown on top of all other windows, even while the other notes are hidden. A note has at most one alarm.
_Avoid_: Reminder, notification, due date

**One-time alarm**:
An alarm at a single date and time. Once it goes off, the note has no alarm.

**Repeating alarm**:
An alarm that goes off every day, every week on a weekday, or every month on a day, at a set time. On a day the month doesn't have, it goes off on the month's last day.
_Avoid_: Recurring, periodic

**Startup alarm**:
An alarm that goes off whenever ePostIt starts.
_Avoid_: On boot

**Missed alarm**:
An alarm that was due while ePostIt wasn't running. It goes off once when ePostIt next starts, however many times it was missed.

**Acknowledge**:
Confirming with OK that you have seen a note whose alarm went off. Until then the note stays on top and is not hidden with the other notes; after it, the note is shown or hidden like the rest, so it hides at once if they are hidden.
_Avoid_: Dismiss, snooze

**Start with Windows**:
A setting that makes ePostIt start when you sign in to Windows.
_Avoid_: Autostart, run at boot
