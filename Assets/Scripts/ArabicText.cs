using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace CuratorStudy
{
    /// <summary>Arabic text presentation at the UI boundary; never alters dialogue/log data.</summary>
    public static class ArabicText
    {
        static Font arabicFont;
        public static Font Font
        {
            get
            {
                if (arabicFont == null) arabicFont = Resources.Load<Font>("Fonts/NotoSansArabicUI-Regular");
                return arabicFont;
            }
        }

        public static bool ContainsArabic(string value) => ArabicShaping.ContainsArabic(value);
        /// <summary>One-line/explicit-line visual string for an unshaped glyph renderer.</summary>
        public static string Shape(string logical) => ArabicShaping.Shape(logical);

        /// <summary>
        /// Set logical text. UIFactory's ArabicLegacyText shapes all dynamic assignments
        /// automatically. This helper also supports ordinary third-party legacy Text objects.
        /// Do not pass a pre-reversed/pre-shaped string to an ArabicLegacyText.
        /// </summary>
        public static void Set(Text target, string logical)
        {
            if (target == null) return;
            if (target is ArabicLegacyText) { target.text = logical ?? ""; return; }
            if (ContainsArabic(logical) && Font != null) target.font = Font;
            target.text = Shape(logical);
        }

        internal static string Wrapped(string logical, TextGenerationSettings settings, TextGenerator measure)
        {
            if (!ContainsArabic(logical)) return logical ?? "";
            // UI strings are plain text. Disable rich text for Arabic so transcript '<'
            // cannot be interpreted as markup. English UI keeps its previous behavior.
            settings.richText = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.resizeTextForBestFit = false;
            var output = new StringBuilder(logical.Length + 16);
            string[] paragraphs = logical.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int p = 0; p < paragraphs.Length; p++)
            {
                if (p > 0) output.Append('\n');
                string joined = ArabicShaping.Join(paragraphs[p]);
                bool rtl = ArabicShaping.IsRightToLeft(paragraphs[p]);
                if (string.IsNullOrEmpty(joined)) continue;
                if (settings.horizontalOverflow != HorizontalWrapMode.Wrap || settings.generationExtents.x <= 1f
                    || settings.font == null || !measure.Populate(joined, settings) || measure.lines.Count <= 1)
                {
                    output.Append(ArabicShaping.Reorder(joined, rtl));
                    continue;
                }
                // Measure connected glyph widths first; reorder each measured line separately.
                // Reversing the whole paragraph before wrapping would read the last words first.
                var lines = measure.lines;
                for (int i = 0; i < lines.Count; i++)
                {
                    int begin = Math.Min(joined.Length, lines[i].startCharIdx);
                    int end = i + 1 < lines.Count ? Math.Min(joined.Length, lines[i + 1].startCharIdx) : joined.Length;
                    if (end <= begin) continue;
                    if (i > 0) output.Append('\n');
                    string line = joined.Substring(begin, end - begin).TrimEnd(' ', '\t', '\n', '\r');
                    output.Append(ArabicShaping.Reorder(line, rtl));
                }
            }
            return output.ToString();
        }
    }
}
