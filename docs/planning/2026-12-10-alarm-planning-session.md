# Alarm feature: planning session

**Date:** 10 December 2026
**Format:** a question-and-answer ("grilling") session between the developer and Claude. Claude asked questions in rounds, each with a recommended answer; the developer accepted, changed or asked for more detail. Terms were written into [`docs/GLOSSARY.md`](../GLOSSARY.md) as they were settled, and one decision became [ADR 0002](../adr/0002-alarm-clock-runs-inside-epostit.md).

**Where things ended up:** the design summary at the end of this document was agreed, and the feature has since been built.

---

## The starting request

> I want to add an alarm functionality. I want to set a time for a note as an alarm time. When alarm goes off then the note gets topmost and it remains topmost till an OK button or image (similar to the waste bin image) is not clicked. There are 3 different forms of alarm. The alarm can be set by an alarm settings dialog and its initiator is an image on the note. A service which keeps the time is also necessary.

## What was checked first

Before asking anything, Claude compared the request with the glossary and the code:

- **The glossary already had a planned "Alarms" section** with *Alarm*, *One-time alarm*, *Repeating alarm*, *Startup alarm*, *Missed alarm*, *Acknowledge* and *Start with Windows*. Parts of the request didn't quite match it, such as "3 forms" and "OK button or image".
- **Hiding the notes closes their windows.** `HideForms` in `TrayApplicationContext` closes every note. So when an alarm goes off while the notes are hidden, that note has to be opened on its own, which the app couldn't do yet.

The developer asked Claude to make sure it had found the glossary. There is only one, `docs/GLOSSARY.md`, and it had been read in full.

---

## Round 1: what an alarm is and how it behaves

| # | Question | Claude's recommendation | Answer |
|---|---|---|---|
| Q1 | **Three forms of alarm.** The glossary lists one-time, repeating and startup, and a repeating alarm has three patterns of its own (daily, weekly, monthly). Are the "3 forms" one-time, repeating and startup? | Yes. Daily, weekly and monthly are *patterns* of a repeating alarm, not separate forms. | Yes |
| Q2 | **One alarm per note.** The glossary says a note has at most one alarm. Keep that, or allow several (e.g. every Monday 9:00 *and* at startup)? | At most one. Two needs means two notes. | Yes |
| Q3 | **The alarm icon on the note.** A bell to the left of the bin, from the same Windows icon font: grey with no alarm, dark with one, and a tooltip showing the next time. Clicking it opens the settings dialog. | Yes, as described. | Yes |
| Q4 | **The "OK" that acknowledges a ringing note.** (a) an OK button on the note while ringing, (b) a checkmark icon styled like the bin, or (c) both? An icon is easy to miss; a button is clear but covers part of the note. | (a) A visible OK button, only while ringing, laid over the bottom strip so the message stays readable. | Yes |
| Q5 | **What going off looks like.** With the notes hidden, only the ringing note appears. With the notes shown, it stays on top, and if you switch to another app the others hide but the ringing note stays. | Yes. A ringing note is never hidden with the others. | Yes |
| Q6 | **Several alarms at once.** Two notes set for 09:00: both come up, each needing its own OK? | Yes. | Yes |
| Q7 | **Using a ringing note.** Can you still type in it, move, resize, recolor or delete it? Does deleting it end the alarm? | Yes, it works like any note, and deleting it ends the alarm. | Yes |
| Q8 | **Sound.** (a) none, (b) the Windows notification sound once, (c) a sound that repeats until acknowledged? | (b) Once. | Yes |
| Q9 | **Missed alarms.** The glossary covers an alarm due while ePostIt wasn't running. What about a PC that was asleep at 09:00 and wakes at 09:40? | It counts as missed too, and goes off once as soon as ePostIt can notice. | Yes |
| Q10 | **Where the clock runs.** (a) inside ePostIt, a timer in the tray app, with missed alarms covering the gaps; or (b) Windows Task Scheduler, which can start ePostIt but brings more moving parts. | (a) Inside ePostIt. | Yes |
| Q11 | **Scope.** Include startup alarms and *Start with Windows* now? | Startup alarms now (they're one of the 3 forms). Start with Windows later, as its own feature. | Yes |

**Answer:** "yes to all".

**Glossary changes:** two new terms, *Going off* (the moment an alarm is reached) and *Ringing* (the state between going off and being acknowledged). *Missed alarm* was widened to cover a sleeping computer, and *Acknowledge* now says each ringing note is acknowledged on its own.

---

## Round 2: the settings dialog and edge cases

| # | Question | Claude's recommendation | Answer |
|---|---|---|---|
| Q1 | **What's in the dialog.** Kind (No alarm / One-time / Repeating / Startup). One-time: a date and a time. Repeating: pattern and time, plus weekdays for weekly or a day of the month for monthly. OK / Cancel. "No alarm" + OK removes the alarm. Times to the minute. | Yes. | Yes. *Repeating daily shows only a time input.* |
| Q2 | **Weekly: one day or several?** The glossary said "on *a* weekday", but people often want Mon–Fri. | One or more weekdays. | "7 days on a week": any combination of the 7 days can be ticked, at least one. |
| Q3 | **A one-time alarm in the past.** Should the dialog refuse it? | Yes: OK disabled, with a short hint. | Yes |
| Q4 | **A ringing note when ePostIt closes.** Does it ring again at the next start? | Yes: it counts as missed. Only OK (or deleting the note) ends ringing. | Yes |
| Q5 | **Changing the alarm on a ringing note.** Does saving a new alarm also acknowledge the current ringing? | Yes. Cancel changes nothing. | Yes |
| Q6 | **After a repeating alarm is acknowledged.** *(More detail was asked for; see below.)* | | |
| Q7 | **Daylight-saving time.** Alarm times are local clock times. A 02:30 alarm on the spring-forward night goes off at 03:00; on the fall-back night, when 02:30 happens twice, it goes off only the first time. | Yes to both. | "Local time". The spring-forward and fall-back handling was taken as agreed. |
| Q8 | **Startup alarm and an already-running app.** A startup alarm goes off when ePostIt *starts*. "Show notes" from the tray doesn't count; exiting and starting again does. | Yes. | Yes |
| Q9 | **Record "clock runs inside ePostIt" as an ADR?** *(More detail was asked for; see below.)* | | |

### Q6 in more detail: when a repeating alarm goes off next

Example: a daily 09:00 alarm.

- **6a: where the next time is counted from.** It rings Monday 09:00 and you press OK at 11:30.
  (i) **From the pattern**: next is Tuesday 09:00, whenever you pressed OK.
  (ii) From when you pressed OK: next is Tuesday 11:30, so the alarm drifts each time you're late.
- **6b: still ringing at the next time.** Monday's alarm is never acknowledged, and Tuesday 09:00 comes.
  (i) Keep ringing quietly.
  (ii) **Go off again**: the note comes to the front again and the sound plays, but it's still *one* ringing that a single OK ends.
  (iii) Count it as two ringings, needing two OKs.

**Recommendation:** 6a (i), 6b (ii).
**Answer:** "6a: i, from the pattern. 6b: ii, goes off again."

### Q9 in more detail: the ADR

An ADR (Architecture Decision Record) is a short note in `docs/adr/` explaining *why* a decision was made, so nobody undoes it later without knowing the reasons. The repo already had one (0001, about fitting notes onto a visible screen). The proposed ADR would record that the alarm clock runs inside ePostIt rather than in Windows Task Scheduler or a Windows service.

**The developer wanted to discuss it first:**

> In the future, I want to synchronize notes in more computers by moving the data to a common place plus a local copy where both computers see in. Maybe a browser shared memory if possible.

**Claude's response:**

- **Browser storage isn't shared between computers.** `localStorage` and IndexedDB belong to one browser profile on one PC. Several computers need a shared place: a **synced folder** (OneDrive, Dropbox, a network share) or a server.
- A **synced folder** is exactly "a shared place plus a local copy on each PC". ePostIt already suits it: one JSON file per note, and each change rewrites only the property that changed.
- **Syncing makes the case for the in-app clock stronger.** With Task Scheduler, each PC holds its own tasks, which go out of date when another PC changes an alarm. With the clock in ePostIt, every copy reads the same note files.
- **But it changes where the alarm's state lives.** "Ringing" and "already went off" can't exist only in one PC's memory, or other PCs would ring again after you pressed OK elsewhere. Those decisions shape the note file now, so they became round 3.

**Answer:** "Probably OneDrive would work well. Clock inside ePostIt."

**Glossary changes:** *Repeating alarm* now allows one or more weekdays and always keeps to its pattern. *Startup alarm* says that calling up the notes doesn't count as starting. *Missed alarm* now includes a note still ringing when ePostIt closed. *Acknowledge* now also happens when a new alarm is set on a ringing note. *Ringing* now says it goes off again if the alarm comes due while still ringing.

---

## Round 3: alarms across several computers (OneDrive)

| # | Question | Claude's recommendation | Answer |
|---|---|---|---|
| Q1 | **Which computers ring.** Office PC and laptop both run ePostIt; a note's alarm comes due. Does it go off on every running computer? | Yes, since you don't know which one you're at. | Yes |
| Q2 | **Acknowledging on one computer.** OK on the office PC: does the note stop ringing on the laptop too, once synced? | Yes. Acknowledging belongs to the note and is saved in its file. | Yes |
| Q3 | **Missed alarms with several computers.** The laptop was off at 09:00; the office PC rang and you pressed OK. At 14:00 you open the laptop. Does it go off there as missed? | No. It only counts as missed if it didn't go off *anywhere*. | No (as recommended) |
| Q4 | **Startup alarms with several computers.** Starting ePostIt on the laptop while the office PC runs: ring (a) only on the laptop, or (b) on both? This contradicts Q2: a startup alarm's ringing would have to be per computer, while other alarms ring per note. Accept that? | (a), and accept it: startup ringing is per computer, everything else per note. | Yes |
| Q5 | **Computers in different time zones.** A daily 09:00 alarm goes off at each computer's own 09:00, not at one shared moment. | Yes. It's a sticky note, not a meeting invitation. | Yes, local time |
| Q6 | **Write ADR 0002 now or after the sync design?** | Now, with syncing as one of the reasons. The sync design itself gets its own ADR later. | Yes, now |

**Glossary changes:** an alarm's time is each computer's local time. *Going off* happens on every running computer. *Acknowledge* ends the ringing everywhere. *Missed* means not gone off on any computer. *Startup alarm* rings only on the computer that started. A contradiction was also fixed: *One-time alarm* now ends when it is *acknowledged*, not when it goes off.

**ADR written:** [0002: The alarm clock runs inside ePostIt](../adr/0002-alarm-clock-runs-inside-epostit.md).

---

## Round 4: the last details

| # | Question | Claude's recommendation | Answer |
|---|---|---|---|
| Q1 | **Save the OK, not the going off.** If two computers write the same file at nearly the same moment, OneDrive keeps both and makes a conflict copy, which would show up as a duplicate note. If every computer wrote "went off at 09:00", that could happen every morning. So write only when OK is pressed (on one computer), and let each computer work out "ringing" and "missed" from that. | Yes. | Yes |
| Q2 | **A new alarm counts only from when it's set.** At 10:00 you set a daily 09:00 alarm. Does it start ringing at once because today's 09:00 has passed? | No. The first time is tomorrow 09:00. | No (as recommended) |
| Q3 | **Sound when several notes go off together.** Once or once per note? | Once. All the notes still come to the front. | Once |
| Q4 | **A deleted note restored from the Recycle Bin.** A note with a daily 09:00 alarm, deleted Monday and restored Wednesday at 14:00: does Wednesday's 09:00 go off as missed? | Yes. It's the same note with the same alarm. | Yes |

**Changes:** the glossary now says a new or changed alarm only goes off at times after it was set. ADR 0002 now explains why only the acknowledgement is saved.

---

## The agreed design

The developer confirmed this summary: "Yes, agreed".

**What an alarm is**
- A note has at most one alarm, of one of three kinds:
  - **One-time**: a date and time. Once acknowledged, the note has no alarm.
  - **Repeating**: a time plus a pattern:
    - **daily**;
    - **weekly** on any of the 7 days;
    - **monthly** on a day (1–31; a day the month lacks becomes its last day).

    The next time always follows the pattern, whenever OK was pressed.
  - **Startup**: goes off each time ePostIt starts, on that computer only. "Show notes" doesn't count.
- Times are each computer's local time. A time the clocks skip for summer time goes off at the first minute after the jump; a time that happens twice goes off only once.
- A new or changed alarm only counts times after it was set.

**Going off and ringing**
- The note comes to the front, stays on top of every window, and plays the Windows notification sound once (once in total, even if several notes go off at the same time).
- Only the ringing note appears. When you switch to another app, the other notes hide but the ringing note stays.
- A ringing note works like any other note. Deleting it ends the alarm.
- If the alarm comes due again while still ringing, it goes off again (to the front, plus the sound), but it's still one ringing that a single OK ends.
- **Acknowledge**: an **OK** button over the bottom strip, shown only while ringing. Saving a new alarm in the dialog also acknowledges.

**Missed alarms**
- An alarm whose time passed while ePostIt was closed or the PC was asleep goes off **once**, as soon as it can, however many times it was missed.
- This also covers a note still ringing when ePostIt closed, and a note restored from the Recycle Bin.

**On the note and in the dialog**
- A **bell** to the left of the bin: grey with no alarm, dark with one. Its tooltip shows the next time.
- Clicking the bell opens the **alarm settings dialog**:
  - **Kind**: No alarm, One-time, Repeating or Startup.
  - **One-time**: a date and a time. OK is disabled if the time has passed.
  - **Repeating**: a pattern and a time. Daily needs only the time, Weekly adds 7 day checkboxes (at least one ticked), and Monthly adds a day of the month.
  - **OK** and **Cancel**. "No alarm" + OK removes the alarm.

**Several computers (OneDrive, later)**
- An alarm goes off on every computer running ePostIt.
- One OK ends the ringing everywhere. Only the acknowledgement is written to the note file; each computer works out ringing and missed from it.
- Startup ringing stays on the computer that started.

**How it's built** (see [ADR 0002](../adr/0002-alarm-clock-runs-inside-epostit.md))
- A timer inside the tray app, set to the next alarm due.
- It also checks when ePostIt starts, when the PC wakes and when the clock changes.
- No Task Scheduler and no Windows service.

**Not part of this work**
- *Start with Windows*.
- The OneDrive sync itself.
- Noticing a note restored from the Recycle Bin without restarting ePostIt.
