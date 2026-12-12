# Coding standards

The rules a change to ePostIt is reviewed against. Each heading is a rule a
review can cite.

## Use the glossary's words

Name types, members and tests with the words in docs/GLOSSARY.md, and avoid
the words it lists under _Avoid_. A new idea gets a glossary entry in the same
change.

## Keep rules out of the forms

Behaviour — what a note, an alarm or the tray does — lives in plain classes
that a test can call without opening a window (see `Alarms/AlarmSchedule.cs`).
Forms and controls (`NoteForm`, `AlarmDialog`, the tray) only wire those
classes to the screen.

## Group code by feature

Code goes in the folder of the feature it belongs to: `Notes/`, `Alarms/`,
`Tray/`. The namespace matches the folder (`ePostIt.Alarms`).

## Test behaviour through public seams

Every change in behaviour ships with tests in `ePostIt.Tests/`. Tests call the
same entry points the app does and assert on what comes back. They do not
reach into private members.

Name tests as sentences: `Daily_alarm_next_goes_off_tomorrow_once_today_has_passed`.

## Keep time and the file system out of the rules

Code that depends on the clock, the time zone or files takes them as
parameters, so a test can supply them (see `AlarmSchedule.Next(alarm, after, zone)`).

## Say why in doc comments

Public types and members get a `<summary>` that says what they are for and
any rule that is not obvious from the code. Do not restate the signature.

## Nullable and formatting

Nullable reference types stay on and the build stays free of warnings.
`dotnet format` decides the layout.
