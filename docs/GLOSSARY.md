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
The set of colors a note can have. For now it is fixed (yellow, green, blue, pink); later the user may be able to set it.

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

## Alarms

**Alarm**:
A moment set on a note at which that note alone is shown on top of all other windows, even while the other notes are hidden. A note has at most one alarm. There are three kinds: one-time, repeating and startup. Its time is the local time of each computer the note is on. A newly set or changed alarm only goes off at times after it was set.
_Avoid_: Reminder, notification, due date

**Going off**:
The moment an alarm is reached: its note is shown on top of all other windows and starts ringing, on every computer running ePostIt. Several notes can go off at once; each rings on its own.
_Avoid_: Firing, triggering

**Ringing**:
The state of a note whose alarm has gone off and has not been acknowledged yet. A ringing note works like any other note (you can type in it, move it, recolor it or delete it), but it stays on top and is never hidden with the other notes. Deleting a ringing note ends its alarm with it. If its alarm comes due again while it is still ringing, it goes off again, but it stays one ringing that a single acknowledge ends. A note still ringing when ePostIt closes goes off again when ePostIt next starts.
_Avoid_: Active, alerting

**One-time alarm**:
An alarm at a single date and time. Once it is acknowledged, the note has no alarm.

**Repeating alarm**:
An alarm that goes off at a set time following a pattern: every day, every week on one or more weekdays, or every month on a day. It always keeps to its pattern: when it is acknowledged doesn't move the next time. On a day the month doesn't have, it goes off on the month's last day.
_Avoid_: Recurring, periodic

**Startup alarm**:
An alarm that goes off whenever ePostIt starts, only on the computer where it started; its ringing stays on that computer. Calling up the notes while ePostIt is already running doesn't count.
_Avoid_: On boot

**Missed alarm**:
An alarm whose time passed without it going off on any computer, because ePostIt wasn't running or the computers were asleep. It goes off once, as soon as ePostIt is running on an awake computer, however many times it was missed.

**Acknowledge**:
Confirming that you have seen a ringing note by clicking its filled red bell, which ends its ringing on every computer. Setting a new alarm on a ringing note acknowledges it too. Each ringing note is acknowledged on its own. After it, the note is shown or hidden like the rest, so it hides at once if they are hidden.
_Avoid_: Dismiss, snooze

**Start with Windows** _(planned)_:
A setting that makes ePostIt start when you sign in to Windows.
_Avoid_: Autostart, run at boot
