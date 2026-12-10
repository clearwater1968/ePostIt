using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ePostIt.Alarms;

/// <summary>
/// How a <see cref="NoteAlarm"/> is written in a note file's "alarm" property:
/// <code>
/// { "kind": "oneTime", "at": "2026-12-24T18:00", "since": "2026-12-10T10:00:00+01:00" }
/// { "kind": "daily",   "time": "09:00", "since": ... }
/// { "kind": "weekly",  "time": "09:00", "days": ["monday", "friday"], "since": ... }
/// { "kind": "monthly", "time": "09:00", "day": 31, "since": ... }
/// { "kind": "startup" }
/// </code>
/// An alarm that can't be read is treated as no alarm, so the note itself still loads.
/// </summary>
public static class NoteAlarmJson
{
    private const string TimeFormat = "HH:mm";
    private const string DateTimeFormat = "yyyy-MM-dd'T'HH:mm";

    public static JsonObject ToJson(NoteAlarm noteAlarm)
    {
        var json = noteAlarm.Alarm switch
        {
            OneTimeAlarm a => new JsonObject
            {
                ["kind"] = "oneTime",
                ["at"] = a.At.ToString(DateTimeFormat, CultureInfo.InvariantCulture),
            },
            RepeatingAlarm { Pattern: DailyPattern } a => Repeating("daily", a),
            RepeatingAlarm { Pattern: WeeklyPattern w } a => Repeating("weekly", a, j =>
                j["days"] = new JsonArray(Enum.GetValues<DayOfWeek>()
                    .OrderBy(d => ((int)d + 6) % 7)   // Monday first
                    .Where(d => w.Days.Contains(d))
                    .Select(d => (JsonNode)JsonValue.Create(d.ToString().ToLowerInvariant()))
                    .ToArray())),
            RepeatingAlarm { Pattern: MonthlyPattern m } a => Repeating("monthly", a, j => j["day"] = m.Day),
            StartupAlarm => new JsonObject { ["kind"] = "startup" },
            _ => throw new ArgumentException($"Unknown alarm: {noteAlarm.Alarm}", nameof(noteAlarm)),
        };

        if (noteAlarm.Alarm is not StartupAlarm)
        {
            json["since"] = noteAlarm.Since.ToString("yyyy-MM-dd'T'HH:mm:ssK", CultureInfo.InvariantCulture);
        }
        return json;
    }

    private static JsonObject Repeating(string kind, RepeatingAlarm alarm, Action<JsonObject>? more = null)
    {
        var json = new JsonObject
        {
            ["kind"] = kind,
            ["time"] = alarm.Time.ToString(TimeFormat, CultureInfo.InvariantCulture),
        };
        more?.Invoke(json);
        return json;
    }

    /// <summary>The alarm in <paramref name="node"/>, or null if there is none or it can't be read.</summary>
    public static NoteAlarm? FromJson(JsonNode? node)
    {
        if (node is not JsonObject json) return null;
        try
        {
            var since = json["since"] is JsonValue s
                && DateTimeOffset.TryParse(s.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                ? parsed
                : DateTimeOffset.MinValue;

            Alarm? alarm = ((string?)json["kind"])?.ToLowerInvariant() switch
            {
                "onetime" => new OneTimeAlarm(DateTime.ParseExact((string)json["at"]!, DateTimeFormat, CultureInfo.InvariantCulture)),
                "daily" => new RepeatingAlarm(new DailyPattern(), Time(json)),
                "weekly" => new RepeatingAlarm(new WeeklyPattern(Days(json["days"])), Time(json)),
                "monthly" => new RepeatingAlarm(new MonthlyPattern(Math.Clamp((int)json["day"]!, 1, 31)), Time(json)),
                "startup" => new StartupAlarm(),
                _ => null,
            };
            return alarm is null ? null : new NoteAlarm(alarm, since);
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or NullReferenceException or ArgumentException)
        {
            return null;
        }
    }

    private static TimeOnly Time(JsonObject json) =>
        TimeOnly.ParseExact((string)json["time"]!, TimeFormat, CultureInfo.InvariantCulture);

    private static WeekDays Days(JsonNode? node)
    {
        var days = WeekDays.None;
        foreach (var day in node?.AsArray() ?? [])
        {
            if (Enum.TryParse<DayOfWeek>((string?)day, ignoreCase: true, out var d)) days |= d.ToWeekDays();
        }
        return days;
    }

    /// <summary>Reads and writes the "alarm" property when a whole note file is (de)serialized.</summary>
    public sealed class Converter : JsonConverter<NoteAlarm?>
    {
        public override bool HandleNull => true;

        public override NoteAlarm? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            FromJson(JsonNode.Parse(ref reader));

        public override void Write(Utf8JsonWriter writer, NoteAlarm? value, JsonSerializerOptions options)
        {
            if (value is null) writer.WriteNullValue();
            else ToJson(value).WriteTo(writer, options);
        }
    }
}
