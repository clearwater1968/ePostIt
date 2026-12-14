# The alarm clock runs inside ePostIt

Alarms go off only while ePostIt is running: the tray app keeps one timer set to the next alarm due, and on start, on waking from sleep and when the PC's clock changes it looks for alarms whose time has passed and makes them go off as missed alarms. We chose this over handing alarms to Windows because the note files then stay the only place alarms live, which matters most once notes are synced between computers through a OneDrive folder: every running ePostIt reads the same files and sees an edited alarm as soon as the file syncs.

## Considered Options

- **Windows Task Scheduler.** Windows would start ePostIt at alarm time even when it isn't running. Rejected: every alarm would need a task registered on every computer, kept in step whenever the alarm is edited (on this computer or, after a sync, on another one), and removed when the note is deleted. Restoring a note from the Recycle Bin would bring back the file but not its task.
- **A separate Windows service.** Always running, independent of the tray app. Rejected: it needs administrator rights to install, and a service cannot show windows on the user's desktop, so it would still have to talk to the tray app to show a note.

## Consequences

- An alarm can't go off while ePostIt isn't running. Missed alarms, and later Start with Windows, cover the gap.
- The note file saves only when the alarm was last acknowledged, written by the one computer where it was acknowledged. Each computer works out on its own whether a note is ringing or missed: its latest alarm time has passed and is not yet acknowledged. Going off writes nothing, because every running computer goes off at the same moment, and two of them writing the same file at once makes OneDrive keep a conflict copy, which ePostIt would show as a duplicate note. So acknowledging on one computer ends the ringing on all of them, and a restarted ePostIt finds an unacknowledged note still ringing. Startup alarms are the exception: their ringing belongs to the computer that started and is not saved in the file.
- Syncing itself (OneDrive, the local copy, conflicts) is not decided here.
