using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Data;

namespace Clementia
{
    internal static class Lang
    {
        private static readonly Dictionary<string, string> Chinese = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> Resources = new Dictionary<string, string>();
        internal static bool IsChinese { get; private set; }

        static Lang()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Clementia.zh.tsv"))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0) continue;
                    var row = line.Split('\t');
                    Chinese.Add(row[1], row[2]);
                    if (row[0] != "-") Resources.Add("L." + row[0], row[1]);
                }
            }
        }

        internal static void Apply(string language)
        {
            IsChinese = language == "zh-CN";
            var app = Application.Current;
            if (app == null) return;
            foreach (var pair in Resources) app.Resources[pair.Key] = Get(pair.Value);
        }

        internal static string Get(string text, params object[] args)
        {
            string translated;
            if (IsChinese && Chinese.TryGetValue(text, out translated)) text = translated;
            return args.Length == 0 ? text : String.Format(CultureInfo.InvariantCulture, text, args);
        }

        public static string Date(DateTime date, bool weekday)
        {
            return IsChinese
                ? date.ToString(weekday ? "M月d日 ddd" : "M月d日", CultureInfo.GetCultureInfo("zh-CN"))
                : date.ToString(weekday ? "ddd, MMM d" : "MMM d", CultureInfo.InvariantCulture);
        }
    }

    // Keep enum names and stored preferences independent of the displayed language.
    public sealed class ChoiceText : IValueConverter
    {
        public object Convert(object value, Type target, object parameter, CultureInfo culture)
        {
            return value == null ? "" : Lang.Get(value.ToString());
        }

        public object ConvertBack(object value, Type target, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
