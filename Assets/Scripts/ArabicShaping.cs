using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CuratorStudy
{
    /// <summary>
    /// Arabic joining and visual ordering for Unity's legacy, unshaped glyph renderer.
    /// Input and game logic keep ordinary Unicode logical order. Presentation forms
    /// are used only at the rendering boundary. This implements the implicit bidi
    /// rules needed by the interview's plain Arabic/Latin UI, not an HTML layout engine.
    /// </summary>
    public static class ArabicShaping
    {
        enum Direction { L, R, AL, EN, AN, ES, ET, CS, ON, WS }
        struct Forms
        {
            public char isolated, final, initial, medial;
            public Forms(int a, int b, int c, int d)
            { isolated = (char)a; final = (char)b; initial = (char)c; medial = (char)d; }
            public bool Previous => final != 0;
            public bool Next => initial != 0;
        }
        sealed class Glyph
        {
            public char basis;
            public string text;
            public Direction direction;
            public int level;
        }

        // Single-letter presentation forms from the Unicode Character Database.
        // The table is generated from Unicode decompositions, never guessed by offsets.
        static readonly Dictionary<char, Forms> forms = CreateForms();
        static Dictionary<char, Forms> CreateForms()
        {
            var result = new Dictionary<char, Forms>();
            result[(char)0x0621] = new Forms(0xfe80, 0, 0, 0);
            result[(char)0x0622] = new Forms(0xfe81, 0xfe82, 0, 0);
            result[(char)0x0623] = new Forms(0xfe83, 0xfe84, 0, 0);
            result[(char)0x0624] = new Forms(0xfe85, 0xfe86, 0, 0);
            result[(char)0x0625] = new Forms(0xfe87, 0xfe88, 0, 0);
            result[(char)0x0626] = new Forms(0xfe89, 0xfe8a, 0xfe8b, 0xfe8c);
            result[(char)0x0627] = new Forms(0xfe8d, 0xfe8e, 0, 0);
            result[(char)0x0628] = new Forms(0xfe8f, 0xfe90, 0xfe91, 0xfe92);
            result[(char)0x0629] = new Forms(0xfe93, 0xfe94, 0, 0);
            result[(char)0x062a] = new Forms(0xfe95, 0xfe96, 0xfe97, 0xfe98);
            result[(char)0x062b] = new Forms(0xfe99, 0xfe9a, 0xfe9b, 0xfe9c);
            result[(char)0x062c] = new Forms(0xfe9d, 0xfe9e, 0xfe9f, 0xfea0);
            result[(char)0x062d] = new Forms(0xfea1, 0xfea2, 0xfea3, 0xfea4);
            result[(char)0x062e] = new Forms(0xfea5, 0xfea6, 0xfea7, 0xfea8);
            result[(char)0x062f] = new Forms(0xfea9, 0xfeaa, 0, 0);
            result[(char)0x0630] = new Forms(0xfeab, 0xfeac, 0, 0);
            result[(char)0x0631] = new Forms(0xfead, 0xfeae, 0, 0);
            result[(char)0x0632] = new Forms(0xfeaf, 0xfeb0, 0, 0);
            result[(char)0x0633] = new Forms(0xfeb1, 0xfeb2, 0xfeb3, 0xfeb4);
            result[(char)0x0634] = new Forms(0xfeb5, 0xfeb6, 0xfeb7, 0xfeb8);
            result[(char)0x0635] = new Forms(0xfeb9, 0xfeba, 0xfebb, 0xfebc);
            result[(char)0x0636] = new Forms(0xfebd, 0xfebe, 0xfebf, 0xfec0);
            result[(char)0x0637] = new Forms(0xfec1, 0xfec2, 0xfec3, 0xfec4);
            result[(char)0x0638] = new Forms(0xfec5, 0xfec6, 0xfec7, 0xfec8);
            result[(char)0x0639] = new Forms(0xfec9, 0xfeca, 0xfecb, 0xfecc);
            result[(char)0x063a] = new Forms(0xfecd, 0xfece, 0xfecf, 0xfed0);
            result[(char)0x0641] = new Forms(0xfed1, 0xfed2, 0xfed3, 0xfed4);
            result[(char)0x0642] = new Forms(0xfed5, 0xfed6, 0xfed7, 0xfed8);
            result[(char)0x0643] = new Forms(0xfed9, 0xfeda, 0xfedb, 0xfedc);
            result[(char)0x0644] = new Forms(0xfedd, 0xfede, 0xfedf, 0xfee0);
            result[(char)0x0645] = new Forms(0xfee1, 0xfee2, 0xfee3, 0xfee4);
            result[(char)0x0646] = new Forms(0xfee5, 0xfee6, 0xfee7, 0xfee8);
            result[(char)0x0647] = new Forms(0xfee9, 0xfeea, 0xfeeb, 0xfeec);
            result[(char)0x0648] = new Forms(0xfeed, 0xfeee, 0, 0);
            result[(char)0x0649] = new Forms(0xfeef, 0xfef0, 0xfbe8, 0xfbe9);
            result[(char)0x064a] = new Forms(0xfef1, 0xfef2, 0xfef3, 0xfef4);
            result[(char)0x0671] = new Forms(0xfb50, 0xfb51, 0, 0);
            result[(char)0x0677] = new Forms(0xfbdd, 0, 0, 0);
            result[(char)0x0679] = new Forms(0xfb66, 0xfb67, 0xfb68, 0xfb69);
            result[(char)0x067a] = new Forms(0xfb5e, 0xfb5f, 0xfb60, 0xfb61);
            result[(char)0x067b] = new Forms(0xfb52, 0xfb53, 0xfb54, 0xfb55);
            result[(char)0x067e] = new Forms(0xfb56, 0xfb57, 0xfb58, 0xfb59);
            result[(char)0x067f] = new Forms(0xfb62, 0xfb63, 0xfb64, 0xfb65);
            result[(char)0x0680] = new Forms(0xfb5a, 0xfb5b, 0xfb5c, 0xfb5d);
            result[(char)0x0683] = new Forms(0xfb76, 0xfb77, 0xfb78, 0xfb79);
            result[(char)0x0684] = new Forms(0xfb72, 0xfb73, 0xfb74, 0xfb75);
            result[(char)0x0686] = new Forms(0xfb7a, 0xfb7b, 0xfb7c, 0xfb7d);
            result[(char)0x0687] = new Forms(0xfb7e, 0xfb7f, 0xfb80, 0xfb81);
            result[(char)0x0688] = new Forms(0xfb88, 0xfb89, 0, 0);
            result[(char)0x068c] = new Forms(0xfb84, 0xfb85, 0, 0);
            result[(char)0x068d] = new Forms(0xfb82, 0xfb83, 0, 0);
            result[(char)0x068e] = new Forms(0xfb86, 0xfb87, 0, 0);
            result[(char)0x0691] = new Forms(0xfb8c, 0xfb8d, 0, 0);
            result[(char)0x0698] = new Forms(0xfb8a, 0xfb8b, 0, 0);
            result[(char)0x06a4] = new Forms(0xfb6a, 0xfb6b, 0xfb6c, 0xfb6d);
            result[(char)0x06a6] = new Forms(0xfb6e, 0xfb6f, 0xfb70, 0xfb71);
            result[(char)0x06a9] = new Forms(0xfb8e, 0xfb8f, 0xfb90, 0xfb91);
            result[(char)0x06ad] = new Forms(0xfbd3, 0xfbd4, 0xfbd5, 0xfbd6);
            result[(char)0x06af] = new Forms(0xfb92, 0xfb93, 0xfb94, 0xfb95);
            result[(char)0x06b1] = new Forms(0xfb9a, 0xfb9b, 0xfb9c, 0xfb9d);
            result[(char)0x06b3] = new Forms(0xfb96, 0xfb97, 0xfb98, 0xfb99);
            result[(char)0x06ba] = new Forms(0xfb9e, 0xfb9f, 0, 0);
            result[(char)0x06bb] = new Forms(0xfba0, 0xfba1, 0xfba2, 0xfba3);
            result[(char)0x06be] = new Forms(0xfbaa, 0xfbab, 0xfbac, 0xfbad);
            result[(char)0x06c0] = new Forms(0xfba4, 0xfba5, 0, 0);
            result[(char)0x06c1] = new Forms(0xfba6, 0xfba7, 0xfba8, 0xfba9);
            result[(char)0x06c5] = new Forms(0xfbe0, 0xfbe1, 0, 0);
            result[(char)0x06c6] = new Forms(0xfbd9, 0xfbda, 0, 0);
            result[(char)0x06c7] = new Forms(0xfbd7, 0xfbd8, 0, 0);
            result[(char)0x06c8] = new Forms(0xfbdb, 0xfbdc, 0, 0);
            result[(char)0x06c9] = new Forms(0xfbe2, 0xfbe3, 0, 0);
            result[(char)0x06cb] = new Forms(0xfbde, 0xfbdf, 0, 0);
            result[(char)0x06cc] = new Forms(0xfbfc, 0xfbfd, 0xfbfe, 0xfbff);
            result[(char)0x06d0] = new Forms(0xfbe4, 0xfbe5, 0xfbe6, 0xfbe7);
            result[(char)0x06d2] = new Forms(0xfbae, 0xfbaf, 0, 0);
            result[(char)0x06d3] = new Forms(0xfbb0, 0xfbb1, 0, 0);
            result[(char)0xfef5] = new Forms(0xfef5, 0xfef6, 0, 0);
            result[(char)0xfef7] = new Forms(0xfef7, 0xfef8, 0, 0);
            result[(char)0xfef9] = new Forms(0xfef9, 0xfefa, 0, 0);
            result[(char)0xfefb] = new Forms(0xfefb, 0xfefc, 0, 0);
            return result;
        }

        public static bool ContainsArabic(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char c in value)
                if ((c >= 0x0600 && c <= 0x06ff) || (c >= 0x0750 && c <= 0x077f)
                    || (c >= 0x08a0 && c <= 0x08ff) || (c >= 0xfb50 && c <= 0xfdff)
                    || (c >= 0xfe70 && c <= 0xfeff)) return true;
            return false;
        }

        public static bool IsRightToLeft(string logical)
        {
            if (logical == null) return false;
            foreach (char c in logical)
            {
                Direction d = Classify(c);
                if (d == Direction.R || d == Direction.AL) return true;
                if (d == Direction.L) return false;
            }
            return ContainsArabic(logical);
        }

        public static string Shape(string logical)
        {
            if (!ContainsArabic(logical)) return logical ?? "";
            string[] paragraphs = logical.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < paragraphs.Length; i++)
                paragraphs[i] = Reorder(Join(paragraphs[i]), IsRightToLeft(paragraphs[i]));
            return string.Join("\n", paragraphs);
        }

        /// <summary>Contextual glyphs in logical order, before line wrapping and bidi.</summary>
        public static string Join(string logical)
        {
            List<Glyph> glyphs = Clusters(logical ?? "");
            for (int i = 0; i + 1 < glyphs.Count; i++)
            {
                if (glyphs[i].basis != '\u0644') continue;
                int ligature = LamAlef(glyphs[i + 1].basis);
                if (ligature == 0) continue;
                glyphs[i].basis = (char)ligature;
                glyphs[i].text = ((char)ligature).ToString()
                    + glyphs[i].text.Substring(1) + glyphs[i + 1].text.Substring(1);
                glyphs.RemoveAt(i + 1);
            }
            var output = new StringBuilder(logical == null ? 0 : logical.Length);
            for (int i = 0; i < glyphs.Count; i++)
            {
                Glyph g = glyphs[i];
                if (g.basis == '\u200c' || g.basis == '\u200d') continue;
                if (forms.TryGetValue(g.basis, out Forms f))
                {
                    bool previous = i > 0 && f.Previous && JoinsNext(glyphs[i - 1].basis);
                    bool next = i + 1 < glyphs.Count && f.Next && JoinsPrevious(glyphs[i + 1].basis);
                    char shaped = previous ? (next ? f.medial : f.final) : (next ? f.initial : f.isolated);
                    if (shaped == 0) shaped = f.isolated;
                    output.Append(shaped).Append(g.text.Substring(1));
                }
                else output.Append(g.text);
            }
            return output.ToString();
        }

        static int LamAlef(char c)
        {
            switch (c)
            {
                case '\u0622': return 0xfef5;
                case '\u0623': return 0xfef7;
                case '\u0625': return 0xfef9;
                case '\u0627': return 0xfefb;
                default: return 0;
            }
        }
        static bool JoinsNext(char c) => c == '\u0640' || c == '\u200d' || (forms.TryGetValue(c, out Forms f) && f.Next);
        static bool JoinsPrevious(char c) => c == '\u0640' || c == '\u200d' || (forms.TryGetValue(c, out Forms f) && f.Previous);

        static List<Glyph> Clusters(string value)
        {
            var result = new List<Glyph>();
            TextElementEnumerator iterator = StringInfo.GetTextElementEnumerator(value);
            while (iterator.MoveNext())
            {
                string element = iterator.GetTextElement();
                // Grapheme segmentation attaches a join control to its preceding Arabic
                // letter. It must remain a separate joining token: ZWNJ breaks both sides,
                // ZWJ joins both sides. Emoji ZWJ sequences stay whole grapheme clusters.
                if (forms.ContainsKey(element[0]) || element[0] == '\u0640')
                {
                    int control = element.IndexOfAny(new[] { '\u200c', '\u200d' });
                    if (control > 0)
                    {
                        string letter = element.Remove(control, 1);
                        result.Add(new Glyph { basis = letter[0], text = letter, direction = Classify(letter[0]) });
                        result.Add(new Glyph { basis = element[control], text = element[control].ToString(), direction = Direction.ON });
                        continue;
                    }
                }
                result.Add(new Glyph { basis = element[0], text = element, direction = Classify(element[0]) });
            }
            return result;
        }

        static Direction Classify(char c)
        {
            if ((c >= '0' && c <= '9') || (c >= '\u06f0' && c <= '\u06f9')) return Direction.EN;
            if ((c >= '\u0660' && c <= '\u0669') || c == '\u066b' || c == '\u066c') return Direction.AN;
            if (c == '+' || c == '-') return Direction.ES;
            if (c == ',' || c == '.' || c == ':' || c == '/' || c == '\u060c') return Direction.CS;
            if (c == '%' || c == '$' || c == '\u066a' || c == '\u00a3' || c == '\u20ac') return Direction.ET;
            if (c == '\u200f') return Direction.R;
            if (c == '\u200e') return Direction.L;
            if (c == '\u061c') return Direction.AL;
            if (c >= '\u0590' && c <= '\u05ff' && char.IsLetter(c)) return Direction.R;
            if (char.IsLetter(c)) return ContainsArabic(c.ToString()) ? Direction.AL : Direction.L;
            if (char.IsWhiteSpace(c)) return Direction.WS;
            return Direction.ON;
        }

        static Direction Strong(Direction d)
            => d == Direction.EN || d == Direction.AN || d == Direction.AL ? Direction.R : d;
        static bool IsNeutral(Direction d) => d == Direction.ON || d == Direction.WS;

        /// <summary>Order a single measured line without reversing embedded numbers or Latin runs.</summary>
        public static string Reorder(string joinedLine, bool rightToLeft)
        {
            List<Glyph> glyphs = Clusters(joinedLine);
            if (glyphs.Count == 0) return "";
            Direction embedding = rightToLeft ? Direction.R : Direction.L;
            Direction previousStrong = embedding;
            // W2/W3: European digits following Arabic have Arabic-number direction.
            foreach (Glyph g in glyphs)
            {
                Direction original = g.direction;
                if (original == Direction.EN && previousStrong == Direction.AL) g.direction = Direction.AN;
                if (original == Direction.L || original == Direction.R || original == Direction.AL) previousStrong = original;
                if (original == Direction.AL) g.direction = Direction.R;
            }
            // W4: decimal/thousands separators stay in their numeric run.
            for (int i = 1; i + 1 < glyphs.Count; i++)
            {
                Direction a = glyphs[i - 1].direction, b = glyphs[i + 1].direction;
                if (a != b) continue;
                if ((glyphs[i].direction == Direction.ES && a == Direction.EN)
                    || (glyphs[i].direction == Direction.CS && (a == Direction.EN || a == Direction.AN)))
                    glyphs[i].direction = a;
            }
            // W5/W6: currency and percentages beside European numbers join that run.
            for (int i = 0; i < glyphs.Count; i++)
            {
                if (glyphs[i].direction != Direction.ET) continue;
                int end = i;
                while (end + 1 < glyphs.Count && glyphs[end + 1].direction == Direction.ET) end++;
                bool number = (i > 0 && glyphs[i - 1].direction == Direction.EN)
                    || (end + 1 < glyphs.Count && glyphs[end + 1].direction == Direction.EN);
                for (int j = i; j <= end; j++) glyphs[j].direction = number ? Direction.EN : Direction.ON;
                i = end;
            }
            previousStrong = embedding;
            foreach (Glyph g in glyphs)
            {
                if (g.direction == Direction.ES || g.direction == Direction.CS || g.direction == Direction.ET) g.direction = Direction.ON;
                if (g.direction == Direction.L || g.direction == Direction.R) previousStrong = g.direction;
                else if (g.direction == Direction.EN && previousStrong == Direction.L) g.direction = Direction.L;
            }
            ResolveBrackets(glyphs, embedding);
            // N1/N2: neutrals inherit matching surrounding direction, or the paragraph.
            for (int i = 0; i < glyphs.Count; i++)
            {
                if (!IsNeutral(glyphs[i].direction)) continue;
                int end = i;
                while (end + 1 < glyphs.Count && IsNeutral(glyphs[end + 1].direction)) end++;
                Direction before = i > 0 ? Strong(glyphs[i - 1].direction) : embedding;
                Direction after = end + 1 < glyphs.Count ? Strong(glyphs[end + 1].direction) : embedding;
                Direction resolved = before == after ? before : embedding;
                for (int j = i; j <= end; j++) glyphs[j].direction = resolved;
                i = end;
            }
            int max = 0;
            foreach (Glyph g in glyphs)
            {
                g.level = rightToLeft ? (g.direction == Direction.R ? 1 : 2)
                    : (g.direction == Direction.R ? 1 : (g.direction == Direction.AN || g.direction == Direction.EN ? 2 : 0));
                max = Math.Max(max, g.level);
            }
            // L2: reverse runs from the highest level down to the lowest odd level.
            for (int level = max; level >= 1; level--)
                for (int i = 0; i < glyphs.Count; i++)
                {
                    if (glyphs[i].level < level) continue;
                    int end = i;
                    while (end + 1 < glyphs.Count && glyphs[end + 1].level >= level) end++;
                    glyphs.Reverse(i, end - i + 1);
                    i = end;
                }
            var result = new StringBuilder(joinedLine.Length);
            foreach (Glyph g in glyphs)
            {
                // Formatting controls and join controls are layout-only.
                if (g.basis == '\u200e' || g.basis == '\u200f' || g.basis == '\u061c'
                    || g.basis == '\u200c' || g.basis == '\u200d'
                    || (g.basis >= '\u202a' && g.basis <= '\u202e')
                    || (g.basis >= '\u2066' && g.basis <= '\u2069')) continue;
                char c = (g.level & 1) != 0 ? Mirror(g.basis) : g.basis;
                result.Append(c).Append(g.text.Substring(1));
            }
            return result.ToString();
        }

        static void ResolveBrackets(List<Glyph> glyphs, Direction embedding)
        {
            var opened = new Stack<int>();
            for (int i = 0; i < glyphs.Count; i++)
            {
                char c = glyphs[i].basis;
                if (c == '(' || c == '[' || c == '{' || c == '\u00ab') { opened.Push(i); continue; }
                if (c != ')' && c != ']' && c != '}' && c != '\u00bb') continue;
                if (opened.Count == 0) continue;
                int start = opened.Pop();
                if (Mirror(glyphs[start].basis) != c) continue;
                Direction opposite = embedding == Direction.R ? Direction.L : Direction.R;
                bool hasEmbedding = false, hasOpposite = false;
                for (int j = start + 1; j < i; j++)
                {
                    Direction inside = Strong(glyphs[j].direction);
                    hasEmbedding |= inside == embedding;
                    hasOpposite |= inside == opposite;
                }
                Direction resolved = embedding;
                if (!hasEmbedding && hasOpposite)
                {
                    Direction before = embedding;
                    for (int j = start - 1; j >= 0; j--)
                        if (!IsNeutral(glyphs[j].direction)) { before = Strong(glyphs[j].direction); break; }
                    resolved = before == opposite ? opposite : embedding;
                }
                glyphs[start].direction = glyphs[i].direction = resolved;
            }
        }

        static char Mirror(char c)
        {
            switch (c)
            {
                case '(': return ')'; case ')': return '(';
                case '[': return ']'; case ']': return '[';
                case '{': return '}'; case '}': return '{';
                case '<': return '>'; case '>': return '<';
                case '\u00ab': return '\u00bb'; case '\u00bb': return '\u00ab';
                default: return c;
            }
        }
    }
}
