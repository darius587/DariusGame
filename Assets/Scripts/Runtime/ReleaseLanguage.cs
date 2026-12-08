using System;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

namespace Zhuzbai.Platformer
{
    internal static class ReleaseLanguage
    {
        internal const string Preference = "Zhuzbai.Language";
        private static readonly string[] Codes = { "en", "ru", "kk" };
        private static readonly Locale[] Locales = new Locale[Codes.Length];
        private static readonly StringTable[] Tables = new StringTable[Codes.Length];
        private static int selected;
        private static TMP_FontAsset font;
        internal static event Action Changed;
        internal static bool IsEnglish => selected == 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            Changed = null;
            selected = Mathf.Max(0, Array.IndexOf(Codes, PlayerPrefs.GetString(Preference, "en")));
            for (int i = 0; i < Codes.Length; i++)
            {
                Locales[i] = Resources.Load<Locale>("Release/Localization/" + Codes[i]);
                Tables[i] = Resources.Load<StringTable>("Release/Localization/Interface_" + Codes[i]);
            }
            var source = Resources.Load<Font>("Release/NotoSans-Regular");
            if (source != null && Shader.Find("TextMeshPro/Mobile/Distance Field") != null)
                font = TMP_FontAsset.CreateFontAsset(source);
        }

        private static string Normalize(string source) => Regex.Replace(source.Trim(), @"\s+", " ");

        internal static void SelectNext()
        {
            selected = (selected + 1) % Codes.Length;
            PlayerPrefs.SetString(Preference, Codes[selected]);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        internal static string Translate(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return source;
            if (source == "LANGUAGE") return Read(source) + " · " + (Locales[selected] != null ? Locales[selected].LocaleName : Codes[selected]);
            if (source == "DARIUS\nGAME") return source;
            if (selected == 0) return source;
            string exact = Find(source);
            if (exact != null) return exact;
            if (source.EndsWith(" — LOCKED", StringComparison.Ordinal))
                return string.Format(Read("{0} — LOCKED"), Read(source.Substring(0, source.Length - 9)));
            if (source.EndsWith(" — COMPLETE", StringComparison.Ordinal))
                return string.Format(Read("{0} — COMPLETE"), Read(source.Substring(0, source.Length - 11)));
            int objective = source.IndexOf("\n\n", StringComparison.Ordinal);
            if (objective >= 0 && source.StartsWith("LEVEL ", StringComparison.Ordinal))
            {
                string header = source.Substring(0, objective);
                int divider = header.IndexOf(" — ", StringComparison.Ordinal);
                if (divider > 6)
                    return string.Format(Read("LEVEL {0} — {1}"), header.Substring(6, divider - 6), Read(header.Substring(divider + 3))) +
                        "\n\n" + Read(source.Substring(objective + 2));
            }
            foreach (var format in Formats)
            {
                Match match = format.pattern.Match(source);
                if (!match.Success) continue;
                var values = new object[match.Groups.Count - 1];
                for (int i = 0; i < values.Length; i++) values[i] = match.Groups[i + 1].Value;
                return string.Format(Read(format.key), values);
            }
            return source;
        }

        private static readonly (Regex pattern, string key)[] Formats =
        {
            (new Regex(@"^LEVEL (\d+)$"), "LEVEL {0}"),
            (new Regex(@"^BEST (\d+)\s+TOTAL COINS (\d+)$"), "BEST {0}    TOTAL COINS {1}"),
            (new Regex(@"^COINS\s+(\d+)\s*/\s*(\d+)\s+HEALTH\s+(\d+)\s*/\s*(\d+)$"), "COINS {0}/{1}    HEALTH {2}/{3}"),
            (new Regex(@"^COINS\s+(\d+)\s*/\s*(\d+)$"), "COINS {0}/{1}"),
            (new Regex(@"^(\d+\s*/\s*\d+) HP$"), "{0} HP"),
            (new Regex(@"^(\d+|–) FPS$"), "{0} FPS")
        };

        private static string Find(string english) =>
            Tables[selected]?.GetEntry(Normalize(english))?.LocalizedValue;

        private static string Read(string english) => Find(english) ?? english;

        internal static void BindScene(UnityEngine.SceneManagement.Scene scene)
        {
            if (font == null) return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var label in root.GetComponentsInChildren<Text>(true))
                    if (!label.TryGetComponent<LocalizedInterfaceLabel>(out _))
                        label.gameObject.AddComponent<LocalizedInterfaceLabel>().Bind(label, font);
        }
    }

    internal sealed class LocalizedInterfaceLabel : MonoBehaviour
    {
        private Text source;
        private TextMeshProUGUI display;
        private string previous;
        private bool previousEnabled;
        private Color sourceColor;

        internal void Bind(Text original, TMP_FontAsset font)
        {
            source = original;
            var child = new GameObject("Localized Label", typeof(RectTransform));
            var rect = (RectTransform)child.transform;
            rect.SetParent(source.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            display = child.AddComponent<TextMeshProUGUI>();
            display.font = font;
            display.raycastTarget = false;
            display.richText = source.supportRichText;
            display.fontStyle = source.fontStyle == FontStyle.Bold ? FontStyles.Bold : FontStyles.Normal;
            display.fontSize = source.fontSize;
            display.enableAutoSizing = true;
            display.fontSizeMin = source.resizeTextForBestFit ? source.resizeTextMinSize : source.fontSize * 0.6f;
            display.fontSizeMax = source.resizeTextForBestFit ? source.resizeTextMaxSize : source.fontSize;
            display.alignment = source.alignment switch
            {
                TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
                TextAnchor.UpperCenter => TextAlignmentOptions.Top,
                TextAnchor.UpperRight => TextAlignmentOptions.TopRight,
                TextAnchor.MiddleLeft => TextAlignmentOptions.Left,
                TextAnchor.MiddleRight => TextAlignmentOptions.Right,
                TextAnchor.LowerLeft => TextAlignmentOptions.BottomLeft,
                TextAnchor.LowerCenter => TextAlignmentOptions.Bottom,
                TextAnchor.LowerRight => TextAlignmentOptions.BottomRight,
                _ => TextAlignmentOptions.Center
            };
            sourceColor = source.color;
            display.color = sourceColor;
            source.RegisterDirtyVerticesCallback(Refresh);
            ReleaseLanguage.Changed += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            if (source == null || display == null) return;
            previous = source.text;
            previousEnabled = source.enabled;
            string localized = ReleaseLanguage.Translate(previous);
            bool translated = localized != previous;
            display.enabled = previousEnabled && translated;
            if (display.text != localized) display.text = localized;
            var color = translated ? new Color(sourceColor.r, sourceColor.g, sourceColor.b, 0) : sourceColor;
            if (source.color != color) source.color = color;
        }

        private void LateUpdate()
        {
            if (source != null && (source.text != previous || source.enabled != previousEnabled)) Refresh();
        }

        private void OnDestroy()
        {
            if (source != null) source.UnregisterDirtyVerticesCallback(Refresh);
            ReleaseLanguage.Changed -= Refresh;
        }
    }
}
