// Port of src/i18n/translate.ts: looks an English UI string up in the exported tables (Assets/Shared/strings).
// Anything not in the table stays English.
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ZombieTag.Logic
{
    public sealed class Translator
    {
        public const string DefaultLanguage = "en";

        static readonly Regex Slot = new Regex(@"\{[0-9]\}");
        static readonly Regex Filled = new Regex(@"\{([0-9])\}");

        readonly Dictionary<string, Dictionary<string, string>> tables;
        readonly HashSet<string> keys;
        readonly List<(Regex Re, string Key)> patterns = new List<(Regex, string)>();

        /** `tables`: language code → (English text → translated text); the "en" table lists every key in order. */
        public Translator(Dictionary<string, Dictionary<string, string>> tables)
        {
            this.tables = tables;
            var all = tables[DefaultLanguage].Keys.ToList();
            keys = new HashSet<string>(all);
            // The pattern with the most fixed text wins, so "{1} coins" never swallows "+{1} coins · +{2} XP".
            foreach (var key in all.Where(k => Slot.IsMatch(k)).OrderByDescending(k => Slot.Replace(k, "").Length))
                patterns.Add((new Regex("^" + string.Join("(.+?)", Slot.Split(key).Select(Regex.Escape)) + @"\z",
                    RegexOptions.Singleline), key));
        }

        public string Translate(string text, string lang)
        {
            if (lang == DefaultLanguage || string.IsNullOrEmpty(text)) return text;
            if (!tables.TryGetValue(lang, out var table)) return text;
            if (Exact(text)) return table.TryGetValue(text, out var whole) ? whole : text;

            // Emoji, symbols and spaces around a string are kept as they are.
            int start = 0;
            while (start < text.Length && Decoration(text, start, out var size)) start += size;
            int end = start;
            for (int i = start; i < text.Length;)
            {
                bool decoration = Decoration(text, i, out var size);
                i += size;
                if (!decoration) end = i;
            }
            string lead = text.Substring(0, start), core = text.Substring(start, end - start), tail = text.Substring(end);

            if (core.Length > 0 && core != text && Exact(core))
                return lead + (table.TryGetValue(core, out var inner) ? inner : core) + tail;

            foreach (var (re, key) in patterns)
            {
                var found = re.Match(core);
                if (!found.Success) continue;
                if (!table.TryGetValue(key, out var template)) return text;
                return lead + Filled.Replace(template, m => Translate(found.Groups[m.Groups[1].Value[0] - '0'].Value, lang)) + tail;
            }
            return text;
        }

        /** Whether the text is a whole entry of the table (entries with {1} are patterns, not texts). */
        bool Exact(string text) => keys.Contains(text) && !Slot.IsMatch(text);

        /** Whether the character at `i` is a space, an emoji or a symbol; `size` is how many chars it takes. */
        static bool Decoration(string s, int i, out int size)
        {
            int c = s[i];
            size = 1;
            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                c = char.ConvertToUtf32(s[i], s[i + 1]);
                size = 2;
            }
            // JavaScript's \s, then the ellipsis, arrows and symbols, emoji, and the emoji joiners.
            return (c >= 9 && c <= 13) || c == 0x20 || c == 0xA0 || c == 0x1680 || (c >= 0x2000 && c <= 0x200A)
                || c == 0x2028 || c == 0x2029 || c == 0x202F || c == 0x205F || c == 0x3000 || c == 0xFEFF
                || c == 0x2026 || (c >= 0x2190 && c <= 0x2BFF) || (c >= 0x1F000 && c <= 0x1FFFF) || c == 0xFE0F || c == 0x200D;
        }
    }
}
