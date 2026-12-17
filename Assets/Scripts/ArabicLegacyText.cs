using UnityEngine;
using UnityEngine.UI;

namespace CuratorStudy
{
    /// <summary>
    /// Drop-in legacy Text retaining its logical .text value. Only mesh generation sees
    /// the shaped visual string, so comparisons, accessibility and saved text stay readable.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class ArabicLegacyText : Text
    {
        readonly TextGenerator measure = new TextGenerator();
        string visual;
        bool visualDirty = true;
        bool rendering;
        bool arabic;
        bool sourceRichText = true;
        Font sourceFont;
        TextAnchor sourceAlignment;

        public string VisualText
        {
            get { EnsureVisual(); return visual; }
        }

        public override string text
        {
            get { return rendering ? visual : base.text; }
            set
            {
                string logical = value ?? "";
                bool nextArabic = ArabicText.ContainsArabic(logical);
                if (!arabic && nextArabic)
                {
                    sourceFont = font;
                    sourceRichText = supportRichText;
                    sourceAlignment = alignment;
                    if (ArabicText.Font != null) font = ArabicText.Font;
                    supportRichText = false;
                    if (alignment == TextAnchor.UpperLeft) alignment = TextAnchor.UpperRight;
                    else if (alignment == TextAnchor.MiddleLeft) alignment = TextAnchor.MiddleRight;
                    else if (alignment == TextAnchor.LowerLeft) alignment = TextAnchor.LowerRight;
                }
                else if (arabic && !nextArabic)
                {
                    if (sourceFont != null) font = sourceFont;
                    supportRichText = sourceRichText;
                    alignment = sourceAlignment;
                }
                arabic = nextArabic;
                visualDirty = true;
                base.text = logical;
            }
        }

        public override void SetVerticesDirty()
        {
            visualDirty = true;
            base.SetVerticesDirty();
        }

        void EnsureVisual()
        {
            if (!visualDirty) return;
            // Font-atlas callbacks may dirty this Text during measurement; guard by
            // clearing the flag first. The current population already uses those glyphs.
            visualDirty = false;
            visual = arabic ? ArabicText.Wrapped(base.text, GetGenerationSettings(rectTransform.rect.size), measure) : base.text;
        }

        protected override void OnPopulateMesh(VertexHelper fill)
        {
            EnsureVisual();
            rendering = true;
            try { base.OnPopulateMesh(fill); }
            finally { rendering = false; }
        }

        public override float preferredWidth
        {
            get
            {
                if (!arabic) return base.preferredWidth;
                var settings = GetGenerationSettings(Vector2.zero);
                return cachedTextGeneratorForLayout.GetPreferredWidth(ArabicText.Shape(base.text), settings) / pixelsPerUnit;
            }
        }

        public override float preferredHeight
        {
            get
            {
                if (!arabic) return base.preferredHeight;
                EnsureVisual();
                var settings = GetGenerationSettings(new Vector2(GetPixelAdjustedRect().size.x, 0f));
                return cachedTextGeneratorForLayout.GetPreferredHeight(visual, settings) / pixelsPerUnit;
            }
        }
    }
}
