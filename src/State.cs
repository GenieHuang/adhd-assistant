using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Xml.Serialization;

namespace Clementia
{
    public sealed partial class State
    {
        public static readonly string FilePath = Profile(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

        // Reuse existing profiles in place, including the original key permissions.
        internal static string Profile(string root)
        {
            string current = Path.Combine(root, "Clementia", "list.xml");
            string previous = Path.Combine(root, "Sprig", "list.xml");
            return !File.Exists(current) && File.Exists(previous) ? previous : current;
        }

        public List<Todo> Tasks = new List<Todo>();
        public List<Todo> History = new List<Todo>();
        public DateTime Day, Ready, Snoozed;
        public Interval Focus, Rest;
        public int BreakMinutes = 10, Gentle = 5, Pout = 10;
        public int Bedtime = 23 * 60, Wake = 8 * 60;
        public bool BedEnabled;
        public bool Bubbles = true;
        public string Language = "en";
        public string Peak = "Flexible", Preferences = "";
        public string Provider = "OpenAI", OpenModel = "gpt-4.1-mini", DeepModel = "deepseek-flash";
        internal int Revision;
        // Session only. Do not save free-form requests in list.xml.
        internal string LatestRequest;
        internal DateTime SubmittedAt;
        public bool OnTop = true;
        public bool Locked;
        public bool ShowDone = true;
        public const int MinSize = 40, MaxSize = 200;
        public int Size = 112;
        public bool Animate = true;
        public Intensity Motion = Intensity.Auto;
        internal readonly Modes Modes = new Modes();
        public string Icon;
        public string Companion;
        public double? Left;
        public double? Top;

        public event Action Changed;
        public event Action<bool> Completed;

        public void Check(Todo item)
        {
            var now = DateTime.Now;
            if (item.Done && item == Active) EndFocus(now);
            if (item.Done || item == Next) Ready = now;
            Arrange(now);
            Save();
            if (item.Done && Completed != null) Completed(Tasks.TrueForAll(t => t.Done));
        }

        public void Resize(int size)
        {
            size = Math.Max(MinSize, Math.Min(size, MaxSize));
            if (Size == size) return;
            // Keep a manually placed icon centered on the same spot.
            Left += (Size - size) / 2.0;
            Top += (Size - size) / 2.0;
            Size = size;
            Save(false);
        }

        public static State Load()
        {
            if (!File.Exists(FilePath)) return new State { Companion = "Zelda" };
            State state;
            using (var file = File.OpenRead(FilePath))
                state = (State)new XmlSerializer(typeof(State)).Deserialize(file);
            // Keep the selected companion when loading an older list.
            if (state.Companion == "Lan") state.Companion = "DeepSeek";
            if (state.Companion == "Penny") state.Companion = "Administrator";
            return state;
        }

        public void Save(bool changesPlan = true)
        {
            if (changesPlan) Revision++;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                string temp = FilePath + ".tmp";
                using (var file = File.Create(temp))
                    new XmlSerializer(typeof(State)).Serialize(file, this);
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
                else File.Move(temp, FilePath);
            }
            catch (Exception error)
            {
                MessageBox.Show(Lang.Get("Changes are only in memory. Clementia will retry on the next change.") + "\n\n" +
                    error.GetBaseException().Message, "Clementia", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            if (Changed != null) Changed();
        }
    }
}
