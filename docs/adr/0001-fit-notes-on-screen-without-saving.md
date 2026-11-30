# Notes are moved onto a visible screen when shown, but the move is not saved

A note's saved position can be off-screen when the monitor it was on has been unplugged, swapped for one with a different resolution, or rearranged. The note then opens where nobody can see it or drag it. So when a note loads, we push it fully inside the working area (the taskbar is excluded) of the screen it is mostly on, or of the nearest screen if it is on none. The note keeps its saved position as long as it already fits. We do **not** write the moved position back to the JSON file. It is saved only when the user moves the note themselves. That way, plugging the monitor back in returns the note to where it was.

## Considered Options

- **Save the moved position right away.** This is simpler, but one session without the external monitor (a laptop away from its dock) would permanently pull every note off that monitor.
- **Move only notes that are on no monitor at all.** We rejected this because notes that are mostly off an edge or behind the taskbar are just as hard to reach.
- **Always move lost notes to the primary screen.** We rejected this because the nearest screen keeps notes roughly where they were (a note from a missing right-hand monitor lands at the right edge).

## Consequences

- `NoteForm` tracks two positions: the saved one (from the file) and the one it was shown at. Closing the note or deactivating it must not count the difference between them as a user move.
- The fit happens on `Load`, after DPI scaling, so it uses the note's real size.
