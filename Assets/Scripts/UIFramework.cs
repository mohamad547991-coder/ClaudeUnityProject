// ============================================================
// UIFramework.cs
// Runtime UI construction kit + the two always-on overlays:
// SubtitleManager (queued radio/dialogue lines anchored to the
// camera) and ScreenFader (comfort fade for teleporting).
//
// All UI is built from code, so the Unity scene stays empty and
// the document's step-by-step instructions cannot drift.
//
// Place at: Assets/Scripts/UIFramework.cs
// ============================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace CuratorStudy
{
    /// <summary>Helpers that create world-space canvases, panels and text.</summary>
    public static class UIFactory
    {
        const int PanelTextureSize = 64;
        const float PanelCornerRadius = 10f;
        const float PanelBorder = 12f;

        static Font font;
        static Material onTopMaterial;
        static Sprite panelSprite;

        static Sprite PanelSprite
        {
            get
            {
                if (panelSprite == null)
                {
                    Texture2D texture = new Texture2D(PanelTextureSize, PanelTextureSize, TextureFormat.RGBA32, true);
                    texture.name = "UIPanel.SharedTexture";
                    texture.wrapMode = TextureWrapMode.Clamp;
                    texture.filterMode = FilterMode.Trilinear;
                    texture.anisoLevel = 0;
                    texture.alphaIsTransparency = true;
                    RuntimeAssets.Own(texture);

                    Color32[] pixels = new Color32[PanelTextureSize * PanelTextureSize];
                    float center = (PanelTextureSize - 1) * 0.5f;
                    for (int y = 0; y < PanelTextureSize; y++)
                    {
                        for (int x = 0; x < PanelTextureSize; x++)
                        {
                            float dx = Mathf.Max(Mathf.Abs(x - center) - (center - PanelCornerRadius), 0f);
                            float dy = Mathf.Max(Mathf.Abs(y - center) - (center - PanelCornerRadius), 0f);
                            float distance = Mathf.Sqrt(dx * dx + dy * dy);
                            float edgeDepth = PanelCornerRadius - distance;
                            float coverage = Mathf.Clamp01(edgeDepth + 0.5f);
                            byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(234f, 248f, (y + 0.5f) / PanelTextureSize));
                            Color32 color = edgeDepth < 1.25f
                                ? new Color32(132, 149, 161, 255)
                                : edgeDepth < 2.75f
                                    ? new Color32(255, 255, 255, 255)
                                    : new Color32(shade, shade, shade, 255);
                            color.a = (byte)Mathf.RoundToInt(coverage * 255f);
                            pixels[y * PanelTextureSize + x] = color;
                        }
                    }
                    texture.SetPixels32(pixels);
                    texture.Apply(true, false);
                    panelSprite = RuntimeAssets.Own(Sprite.Create(texture,
                        new Rect(0f, 0f, PanelTextureSize, PanelTextureSize), new Vector2(0.5f, 0.5f),
                        100f, 0, SpriteMeshType.FullRect,
                        new Vector4(PanelBorder, PanelBorder, PanelBorder, PanelBorder)));
                    panelSprite.name = "UIPanel.SharedSprite";
                }
                return panelSprite;
            }
        }

        /// <summary>UI material that ignores the depth buffer (HUD never hides behind a wall).</summary>
        static Material OnTopMaterial
        {
            get
            {
                if (onTopMaterial == null)
                {
                    onTopMaterial = new Material(Shader.Find("UI/Default"));
                    onTopMaterial.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                }
                return onTopMaterial;
            }
        }

        /// <summary>Call after building a canvas: every Graphic on it renders on top of the scene.</summary>
        public static void MakeOnTop(Canvas c)
        {
            Graphic[] gs = c.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < gs.Length; i++) gs[i].material = OnTopMaterial;
        }

        public static Font BuiltinFont
        {
            get
            {
                if (font == null)
                {
                    try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                    catch { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                }
                return font;
            }
        }

        /// <summary>
        /// Creates a world-space canvas. Canvas width/height are given in METERS
        /// (internal resolution is 1000 px per meter, so fontSize ~ 30-40 reads well
        /// at conversation distance). The visible face of a canvas is its -Z side.
        /// </summary>
        public static Canvas WorldCanvas(Transform parent, Vector3 localPos, float widthM, float heightM, int sortOrder, string name)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            Canvas c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.sortingOrder = sortOrder;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1000f, 1000f * heightM / Mathf.Max(0.01f, widthM));
            rt.localScale = Vector3.one * (widthM / 1000f);
            return c;
        }

        public static Image Panel(Canvas c, Color color)
        {
            GameObject go = new GameObject("Panel");
            go.transform.SetParent(c.transform, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.sprite = PanelSprite;
            img.type = Image.Type.Sliced;
            img.fillCenter = true;
            Stretch(go.GetComponent<RectTransform>());
            return img;
        }

        public static Text Text(Canvas c, string txt, int size, Color color,
            Vector2 anchorMin, Vector2 anchorMax, TextAnchor anchor, bool bold = false)
        {
            GameObject go = new GameObject("UIText");
            go.transform.SetParent(c.transform, false);
            Text t = go.AddComponent<ArabicLegacyText>();
            t.font = BuiltinFont;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = new Vector2(6f, 3f);
            rt.offsetMax = new Vector2(-6f, -3f);
            t.text = txt;
            return t;
        }

        /// <summary>Assign logical Unicode text; Arabic rendering is handled automatically.</summary>
        public static void SetText(Text target, string logical) => ArabicText.Set(target, logical);

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>Rotates a canvas so its visible (-Z) face points along 'dir'.</summary>
        public static void Face(Transform t, Vector3 dir)
        {
            t.rotation = Quaternion.LookRotation(-dir.normalized);
        }
    }

    /// <summary>
    /// Queued subtitle lines drawn on a small panel below the centre of view.
    /// 'radio' lines are preceded by a short static squelch.
    /// </summary>
    public class SubtitleManager : MonoBehaviour
    {
        public static SubtitleManager Instance { get; private set; }

        class Line { public string text; public float dur; public bool radio; }

        readonly Queue<Line> queue = new Queue<Line>();
        Text text;
        CanvasGroup group;
        bool busy;

        void Awake()
        {
            Instance = this;
            // Lives on the lazy-follow HUD (1 m ahead), not glued 0.55 m in front of the eyes.
            Canvas c = UIFactory.WorldCanvas(PlayerRig.Instance.Hud, new Vector3(0f, -0.34f, 0f), 1.1f, 0.34f, 40, "Subtitles");
            UIFactory.Panel(c, new Color(0.012f, 0.022f, 0.032f, 0.88f));
            text = UIFactory.Text(c, "", 38, new Color(0.96f, 0.98f, 1f),
                new Vector2(0.05f, 0.10f), new Vector2(0.95f, 0.90f), TextAnchor.MiddleCenter);
            text.lineSpacing = 1.08f;
            UIFactory.MakeOnTop(c);
            group = c.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.alpha = 0f;
        }

        public void Say(string s, float duration = 4f, bool radio = false)
        {
            if (GameManager.Instance != null && GameManager.Instance.InterrogationMode) return;
            queue.Enqueue(new Line { text = s, dur = duration, radio = radio });
            if (!busy) StartCoroutine(Pump());
        }

        public void SayImmediate(string s, float duration = 8f)
        {
            if (GameManager.Instance != null && GameManager.Instance.InterrogationMode) return;
            StopAllCoroutines();
            queue.Clear(); busy = false;
            Say(s, duration, false);
        }

        IEnumerator Pump()
        {
            busy = true;
            while (queue.Count > 0)
            {
                Line l = queue.Dequeue();
                if (l.radio) AudioManager.Instance.Play("RadioStatic", 0.35f);
                text.fontSize = l.text.Length > 260 ? 30 : 36;
                text.text = l.text;
                yield return Fade(1f, 0.15f);
                yield return new WaitForSeconds(l.dur);
                yield return Fade(0f, 0.25f);
            }
            busy = false;
        }

        IEnumerator Fade(float target, float dur)
        {
            float start = group.alpha, t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                group.alpha = Mathf.Lerp(start, target, t / dur);
                yield return null;
            }
            group.alpha = target;
        }
    }

    /// <summary>
    /// Comfortable VR HUD anchor: sits 'Distance' metres along the gaze and
    /// eases toward it only once you look away by more than a few degrees,
    /// so text is never rigidly glued to your head (a common cause of
    /// discomfort). Always keeps the horizon level and faces the viewer.
    /// </summary>
    public class LazyFollow : MonoBehaviour
    {
        public float Distance = 1.0f;
        public float DeadZoneDeg = 10f;   // free head movement before the HUD reacts
        public float FullSpeedDeg = 40f;  // beyond this it follows at full speed
        public float FollowSpeed = 5f;

        Vector3 dir = Vector3.forward;
        bool initialised;

        void LateUpdate()
        {
            PlayerRig rig = PlayerRig.Instance;
            if (rig == null || rig.Cam == null) return;

            Transform cam = rig.Cam.transform;
            Vector3 gaze = cam.forward;
            if (!initialised)
            {
                dir = gaze;
                initialised = true;
            }

            float angle = Vector3.Angle(dir, gaze);
            float urgency = Mathf.InverseLerp(DeadZoneDeg, FullSpeedDeg, angle);
            dir = Vector3.Slerp(dir, gaze, (1f - Mathf.Exp(-FollowSpeed * Time.unscaledDeltaTime)) * urgency).normalized;

            transform.position = cam.position + dir * Distance;
            transform.rotation = Quaternion.LookRotation(transform.position - cam.position, Vector3.up);
        }
    }

    /// <summary>Fullscreen black fade attached 0.32 m in front of the eyes.</summary>
    public class ScreenFader : MonoBehaviour
    {
        public static ScreenFader Instance { get; private set; }

        CanvasGroup group;

        void Awake()
        {
            Instance = this;
            Transform cam = PlayerRig.Instance.Cam.transform;
            Canvas c = UIFactory.WorldCanvas(cam, new Vector3(0f, 0f, 0.32f), 1.5f, 1.5f, 500, "ScreenFade");
            Image fade = UIFactory.Panel(c, Color.black);
            fade.sprite = null;
            fade.type = Image.Type.Simple;
            UIFactory.MakeOnTop(c);   // objects held right at your face must fade too
            group = c.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.alpha = 0f;
        }

        public void SetInstant(float a)
        {
            StopAllCoroutines();
            group.alpha = a;
        }

        public void Fade(float target, float dur)
        {
            StopAllCoroutines();
            if (dur <= 0f) { group.alpha = target; return; }
            StartCoroutine(Run(target, dur));
        }

        IEnumerator Run(float target, float dur)
        {
            float start = group.alpha, t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(start, target, t / dur);
                yield return null;
            }
            group.alpha = target;
        }
    }
}
