using System;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using System.Web.Script.Serialization;
using System.Security.AccessControl;
using System.Security.Principal;
using Clementia;

class Day
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static void Reject(Action action, string name)
    {
        try { action(); }
        catch (PlanError) { Check(true, name); return; }
        throw new Exception(name);
    }

    static void Timers(DateTime now)
    {
        foreach (int duration in new[] { 30, 50 })
        {
            var s = new State { Day = now.Date, Ready = now };
            var task = new Todo { Text = "Write", Minutes = duration, Sessions = duration == 50 ? 2 : 1 };
            s.Tasks.Add(task);
            s.Arrange(now);
            Check(s.Reminder(now.AddMinutes(5)) == 1 && s.Reminder(now.AddMinutes(10)) == 2, "reminder thresholds");
            int planned = task.Sessions;
            var cursor = now;
            for (int i = 0; i < planned; i++)
            {
                Check(s.StartFocus(cursor) && s.Reminder(cursor.AddMinutes(11)) == 0, "manual start");
                cursor = cursor.AddMinutes(duration + 3);
                Check(s.Focus.Display(cursor) == "+03:00" && s.Rest == null, "count up without auto break");
                Check(s.FinishSession(cursor) && s.Focus == null && s.Rest == null, "wait for next click");
            }
            Check(task.Minutes == duration && task.Sessions == planned + 1 && task.Finished == planned, "one equal extension");
            s.StartFocus(cursor);
            s.ToggleBreak(cursor.AddMinutes(2));
            var saved = State.Load();
            Check(saved.Rest.Display(cursor.AddMinutes(16)) == "+04:00" && saved.Focus.Elapsed(cursor.AddMinutes(16)) == 120, "overtime break, paused focus and reload");
            saved.ToggleBreak(cursor.AddMinutes(16));
            Check(saved.Focus.Paused && saved.Rest == null, "manual resume after break");
            saved.Active.Done = true;
            saved.Check(saved.Active);
            Check(saved.Focus == null && saved.Next == null, "early completion");
        }
    }

    static void Estimates(DateTime now)
    {
        var s = new State { Day = now.Date, Ready = now };
        var old = new Todo { Id = "old", Text = "Report", Minutes = 45, Sessions = 2, Start = now };
        var started = new Todo { Id = "started", Text = "Analysis", Minutes = 40, Sessions = 4, Finished = 1 };
        s.Tasks.Add(old);
        s.Tasks.Add(started);
        var input = Plan.Input(s, now, "Update the plan", false);
        Check(!input.Contains("\"sessions\":2") && input.Contains("\"sessions\":4"),
            "reassess unstarted tasks without priming the model with old counts");

        var json = new JavaScriptSerializer();
        var rows = new[] { 5, 30, 31, 90, 95, 180, 480 }.Select(effort => new {
            id = effort == 95 ? "old" : "", title = "Work", meeting = false, start = "2026-01-02 09:00",
            minutes = 30, effortMinutes = effort, reason = "Editing and review."
        }).ToList();
        rows.Add(new { id = "started", title = "Analysis", meeting = false, start = "2026-01-02 10:00",
            minutes = 60, effortMinutes = 60, reason = "" });
        var answer = json.Serialize(new { note = "Plan", items = rows });
        var plan = Plan.Parse(s, answer, false, now);
        Check(plan.Tasks.Select(t => t.Sessions).SequenceEqual(new[] { 1, 1, 2, 3, 4, 6, 16, 4 }),
            "round effort up to whole sessions while preserving started work");
        Check(old.Sessions == 2 && plan.Estimates["old"].Contains("95 min") && !plan.Estimates.ContainsKey("started"),
            "preview explains only fresh estimates and leaves existing counts unchanged");
        Reject(() => Plan.Parse(s, answer.Replace("\"effortMinutes\":95", "\"effortMinutes\":0"), false, now),
            "reject missing productive time");
        Reject(() => Plan.Parse(s, answer.Replace("\"effortMinutes\":480", "\"effortMinutes\":481"), false, now),
            "reject oversized session count without silently shrinking work");
    }

    static void Planning(DateTime now)
    {
        var s = new State { Day = now.Date, Ready = now, Peak = "Night", Preferences = "quiet", BedEnabled = true, Bedtime = 90 };
        Check(!s.Night(now) && s.Night(now.Date.AddDays(1).AddHours(2)), "bedtime after midnight");
        s.Tasks.Add(new Todo { Text = "old", Id = "old" });
        s.Tasks.Add(new Todo { Text = "closed", Done = true });
        s.Tasks.Add(new Todo { Text = "meeting", Meeting = true, Start = now, Minutes = 30 });
        s.LatestRequest = "private draft";
        s.SubmittedAt = now;
        s.RefreshDay(now.Date.AddDays(1).AddHours(2));
        Check(s.Tasks.Count == 3 && !s.Remaining.Any(), "work past midnight");
        Check(s.LatestRequest == "private draft" && !File.ReadAllText(State.FilePath).Contains("private draft") &&
            State.Load().SubmittedAt == default(DateTime), "latest submission stays in memory across midnight");
        now = now.AddDays(1);
        s.RefreshDay(now);
        Check(s.LatestRequest == null && s.SubmittedAt == default(DateTime), "latest submission expires on day change");
        s = State.Load();
        Check(s.Remaining.Single().Text == "old" && s.Tasks.Count == 0, "only unfinished work returns");
        var progress = new Todo { Text = "current", Id = "active", Minutes = 30 };
        s.Tasks.Add(progress);
        s.Tasks.Add(new Todo { Text = "finished", Done = true });
        s.StartFocus(now);
        var input = Plan.Input(s, now, "Please help", true);
        Check(input.Contains("old") && input.Contains("Night") && !input.Contains("closed") &&
              !Plan.Input(s, now, "Please help", false).Contains("old"), "carry consent and preferences");
        var local = new DateTime(2026, 2, 4, 1, 15, 0, DateTimeKind.Local);
        var night = Plan.Input(s, local, "", false);
        Check(night.Contains("\"localTime\":\"2026-02-04 01:15\"") && night.Contains("\"dayEnds\":\"2026-02-04 04:00\"") &&
            night.Contains(TimeZoneInfo.Local.Id) && night.Contains(local.ToString("zzz")) &&
            Plan.Instructions("en", local).Contains("2026-02-04 01:15"), "computer local time, zone, offset and overnight cutoff");
        s.LatestRequest = "previous submission";
        var body = Client.Body(s, now, "Please help", true);
        Check(body.Contains("json_schema") && body.Contains("\"strict\":true") && body.Contains(input.Replace("\"", "\\\"")) &&
            !body.Contains(s.LatestRequest), "OpenAI JSON schema request includes only current prompt");
        s.Provider = "DeepSeek";
        body = Client.Body(s, now, "Please help", true);
        Check(body.Contains("thinking") && !body.Contains("store") && !body.Contains(s.LatestRequest), "DeepSeek JSON request");
        var items = new object[] {
            new { id="active", title="ignored", minutes=100, effortMinutes=900 },
            new { id="old", title="old", start="2026-01-03 10:00", minutes=50, effortMinutes=90 },
            new { id="", title="Zoom", start="2026-01-03 10:15", minutes=30, effortMinutes=0, meeting=true },
            new { id="", title="new", start="2026-01-03 11:00", minutes=25, effortMinutes=25 }
        };
        var serializer = new JavaScriptSerializer();
        string json = serializer.Serialize(new { items=items });
        var reply = serializer.Serialize(new { choices=new[] { new { message=new { content=json } } } });
        var draft = Plan.Parse(s, Client.Extract(reply), true, now);
        Check(draft.Tasks[1].At == now.AddMinutes(105) && s.Tasks.Count == 2, "meeting gap and preview isolation");
        Reject(() => Plan.Parse(s, json.Replace("10:15","09:15"), true, now), "reject active conflict");
        Reject(() => Plan.Parse(s, json.Replace("50,", "-1,"), true, now), "reject invalid duration");
        Reject(() => Plan.Parse(s, serializer.Serialize(new { items=items.Skip(1).ToArray() }), true, now), "reject lost tasks");
        s.Resize(140);
        Check(draft.Current(s), "icon changes keep the current proposal");
        s.Save();
        Reject(() => draft.Apply(s, now), "reject stale proposal");
        var running = s.Focus;
        Plan.Parse(s, json, true, now).Apply(s, now);
        Check(s.Tasks.Count == 5 && !s.Remaining.Any() && s.Active.Minutes == 30 && s.Focus == running && s.Tasks[0].Done, "accept preserves progress and appends");
    }

    static void Overnight(DateTime now)
    {
        var s = new State { Day = now.Date, Ready = now };
        s.Tasks.Add(new Todo { Text = "Research", Minutes = 30 });
        s.Tasks.Add(new Todo { Text = "Call", Meeting = true, Start = now.AddMinutes(40), Minutes = 25 });
        s.Arrange(now);
        s.RefreshDay(now.AddMinutes(15));
        Check(s.Next.At == now.AddMinutes(65) && !s.StartFocus(now.AddMinutes(15)), "delayed start moves past meeting");
        s.RefreshDay(now.AddMinutes(66));
        Check(s.Reminder(now.AddMinutes(66)) == 0, "no immediate nag after meeting");
        var start = now.Date.AddDays(1).AddHours(3.5);
        s.StartFocus(start);
        var later = start.AddMinutes(35);
        var reboot = State.Load();
        s.RefreshDay(later);
        Check(s.Active != null && s.Focus.Display(later) == "+05:00", "active flow across day boundary");
        reboot.RefreshDay(later, true);
        Check(reboot.Focus == null && reboot.Remaining.Single().Text == "Research", "unfinished session offered on next boot");
    }

    static void Meetings(DateTime now)
    {
        var state = new State { Day = now.Date, Ready = now };
        var first = new Todo { Id = "a", Text = "Send email" };
        var second = new Todo { Id = "b", Text = "Write report" };
        var call = new Todo { Id = "call", Text = "Zoom" };
        state.Tasks.Add(first);
        state.Tasks.Add(second);
        Check(state.SetMeeting(call, "9:30 AM", "10:00", now) == null && call.Minutes == 30, "manual meeting accepts 12h and 24h");
        state.Tasks.Add(call);
        state.Arrange(now);
        Check(state.Next == null && !state.StartFocus(now) && state.Reminder(now.AddHours(4)) == 0,
            "no default timer or reminders before assessment");
        Check(state.SetMeeting(new Todo(), "9:45", "10:20", now) != null, "reject overlapping meeting");
        Check(state.SetMeeting(call, "10:30", "10:00", now) != null && call.Minutes == 30, "bad meeting edit leaves original intact");
        Check(state.SetMeeting(call, "9:40", "10:10", now) == null && call.Start == now.AddMinutes(40), "edit meeting in place");
        var late = new Todo();
        Check(state.SetMeeting(late, "23:30", "00:15", now) == null && late.Minutes == 45, "meeting across midnight");
        Check(state.SetMeeting(late, "03:30", "04:00", now) == null && late.Minutes == 30, "meeting ending at day boundary");
        Check(state.SetMeeting(late, "03:30", "05:00", now) != null && state.SetMeeting(late, "25:00", "", now) != null,
            "invalid time and day boundary");

        var input = Plan.Input(state, now, "", false);
        Check(input.Contains("\"minutes\":null,\"sessions\":null") && !input.Contains("\"minutes\":25"), "unassessed tasks sent without default interval");
        var answer = new JavaScriptSerializer().Serialize(new { items = new object[] {
            new { id="a",title="Email",start="2026-01-02 09:00",minutes=15,effortMinutes=15 },
            new { id="b",title="Report",start="2026-01-02 09:20",minutes=50,effortMinutes=100 },
            new { id="call",title="Zoom",start="2026-01-02 11:00",minutes=90,effortMinutes=0,meeting=true }
        }});
        var proposal = Plan.Parse(state, answer, false, now);
        Check(first.Untimed && second.Untimed, "estimates stay in preview until accepted");
        proposal.Apply(state, now);
        var saved = State.Load();
        saved.RefreshDay(now, true);
        Check(saved.Next.Minutes == 15 && saved.Tasks[1].Minutes == 50 && saved.Tasks[1].Sessions == 2,
            "individual AI estimates survive restart");
        Check(saved.Meetings.Single().Start == call.Start && saved.Meetings.Single().Minutes == 30 &&
            saved.Tasks[1].At == call.End, "preserve meeting and plan around it");
        saved.StartFocus(now);
        Check(saved.SetMeeting(new Todo(), "09:10", "09:20", now) != null, "avoid active focus conflicts");
        saved.Focus.Toggle(now.AddMinutes(2));
        var extra = new Todo { Text = "Quick call" };
        Check(saved.SetMeeting(extra, "09:10", "09:20", now.AddMinutes(2)) == null, "allow a new meeting while paused");
        saved.Tasks.Add(extra);
        Check(saved.ResumeAt(now.AddMinutes(3)) == extra.End, "resume only when there is room for remaining focus time");
    }

    static void Storage()
    {
        string fake = Guid.NewGuid().ToString("N");
        foreach (var provider in new[] { "OpenAI", "DeepSeek" })
        {
            Keys.Save(provider, fake);
            var path = Keys.FileName(provider);
            var acl = File.GetAccessControl(path);
            var rules = acl.GetAccessRules(true, true, typeof(SecurityIdentifier));
            Check(acl.AreAccessRulesProtected && rules.Count == 1 &&
                ((FileSystemAccessRule)rules[0]).IdentityReference.Equals(WindowsIdentity.GetCurrent().User), "user-only file ACL");
            Check(Keys.Read(provider) == fake && !File.ReadAllText(path).Contains(fake) &&
                !File.ReadAllText(State.FilePath).Contains(fake), "encrypted round trip, no secret in list");
            Keys.Save(provider, fake + "2");
            Check(Keys.Read(provider) == fake + "2", "key replacement");
            Keys.Delete(provider);
            Check(!Keys.Exists(provider), "key deletion");
        }
    }

    static void Replies(DateTime now)
    {
        var s = new State { Day = now.Date, Language = "zh-CN" };
        Lang.Apply(s.Language);
        var serializer = new JavaScriptSerializer();
        const string title = "写「进度」报告";
        string result = serializer.Serialize(new {
            note = "上午写报告，下午开会。",
            items = new object[] {
                new { id="", title=title, meeting=false, start="2026-01-02 09:00", minutes=40, effortMinutes=75, reason="起草和校对" },
                new { id="", title="项目会议", meeting=true, start="2026-01-02 14:00", minutes=30, effortMinutes=0, reason="" }
            }
        });
        foreach (var provider in new[] { "OpenAI", "DeepSeek" })
        {
            s.Provider = provider;
            string body = Client.Body(s, now, "安排今天", false);
            Check(body.Contains("Simplified Chinese") && body.Contains("minutes") && body.Contains("effortMinutes") && body.Contains("reason")
                && body.Contains(provider == "OpenAI" ? "json_schema" : "json_object"), provider + " prompt and format");
            string content = provider == "DeepSeek" ? "```json\n" + result + "\n```" : result;
            string wire = serializer.Serialize(new { choices = new[] {
                new { finish_reason = "stop", message = new { content = content, reasoning_content = "ignore" } }
            } });
            var plan = Plan.Parse(s, Client.Extract(wire), false, now);
            Check(plan.Note.StartsWith("上午") && plan.Tasks[0].Text == title &&
                plan.Tasks[0].Details.Contains("40 分钟 × 2 次") && plan.Tasks[1].Meeting &&
                plan.Estimates.Single().Value.Contains("预计需要专注 75 分钟\n起草和校对"),
                provider + " extract Chinese note, title, meeting and estimates");
            Reject(() => Client.Extract(wire.Replace("\"stop\"", "\"length\"")), "reject incomplete reply");
        }
        Reject(() => Client.Extract("{\"choices\":[{\"message\":{\"content\":\"   \"}}]}"), "reject empty reply");
        Reject(() => Client.Extract("{\"choices\":[{\"message\":{\"refusal\":\"Stop\",\"content\":\"{}\"}}]}"), "reject refusal");
        Reject(() => Plan.Parse(s, "broken", false, now), "reject non-JSON plan");
        Reject(() => Plan.Parse(s, result.Replace("\"minutes\":40", "\"分钟\":40"), false, now), "reject translated field names");
        Check(s.Tasks.Count == 0, "testing replies never applies a plan");
        Lang.Apply("en");
        Check(Plan.Instructions("en", now).Contains("Use English") && Lang.Get("Meeting") == "Meeting", "English restored");
    }

    [STAThread] static int Main()
    {
        string temp = Path.Combine(Path.GetTempPath(), "clementia-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path = Path.Combine(temp, "list.xml");
            typeof(State).GetField("FilePath").SetValue(null, path);
            if (State.FilePath != path) throw new Exception("test isolation");
            new XmlSerializer(typeof(State));
            var now = new DateTime(2026, 1, 2, 9, 0, 0, DateTimeKind.Local);
            Directory.CreateDirectory(temp);
            string current = Path.Combine(temp, "Clementia", "list.xml");
            string previous = Path.Combine(temp, "Sprig", "list.xml");
            Check(State.Profile(temp) == current, "fresh installation uses Clementia");
            Directory.CreateDirectory(Path.GetDirectoryName(previous));
            File.WriteAllText(previous, "<State/>");
            Check(State.Profile(temp) == previous, "preserve existing profile");
            Directory.CreateDirectory(Path.GetDirectoryName(current));
            File.WriteAllText(current, "<State/>");
            Check(State.Profile(temp) == current, "prefer existing Clementia profile");
            foreach (string data in new[] { current, previous })
            {
                File.Delete(data);
                Directory.Delete(Path.GetDirectoryName(data));
            }
            Check(State.Load().Companion == "Zelda", "default mascot");
            File.WriteAllText(path, "<State><Companion>Lan</Companion></State>");
            Check(State.Load().Companion == "DeepSeek", "restore whale mascot");
            File.WriteAllText(path, "<State><Companion>Penny</Companion></State>");
            Check(State.Load().Companion == "Administrator", "restore penguin mascot");
            File.WriteAllText(path, "<State><Tasks><Todo><Text>legacy</Text><Done>false</Done></Todo></Tasks></State>");
            var legacy = State.Load();
            legacy.RefreshDay(now);
            Check(legacy.Tasks.Single().Untimed && legacy.Day == now.Date, "legacy list without estimates");
            legacy.Tasks.Add(new Todo { Text = "old placeholder", Minutes = 25 });
            legacy.Tasks.Add(new Todo { Text = "assessed", Minutes = 25, Start = now });
            legacy.RefreshDay(now, true);
            Check(legacy.Tasks[1].Untimed && legacy.Next.Text == "assessed", "remove only unused manual placeholders");
            Timers(now);
            Estimates(now);
            Meetings(now);
            Planning(now);
            Overnight(now);
            Replies(now);
            Storage();
            File.Delete(path);
            Directory.Delete(Path.Combine(temp,"Keys"));
            Directory.Delete(temp);
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
