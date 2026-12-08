using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;

namespace Zhuzbai.Platformer.Editor
{
    internal static class ReleaseLocalizationValidation
    {
        [MenuItem("Tools/Zhuzbai/Validate Release Localization")]
        public static void Validate()
        {
            const string path = "Release/Localization/";
            var english = Resources.Load<StringTable>(path + "Interface_en");
            if (english == null || english.SharedData == null)
                throw new InvalidOperationException("The English string table is missing its shared data.");
            foreach (string code in new[] { "en", "ru", "kk" })
            {
                var locale = Resources.Load<Locale>(path + code);
                var table = Resources.Load<StringTable>(path + "Interface_" + code);
                if (locale == null || locale.Identifier.Code != code || table == null ||
                    table.LocaleIdentifier.Code != code || table.SharedData != english.SharedData ||
                    english.SharedData.Entries.Any(entry => string.IsNullOrWhiteSpace(table.GetEntry(entry.Id)?.LocalizedValue)))
                    throw new InvalidOperationException("Incomplete release localization for " + code + ".");
            }

            var source = Resources.Load<Font>("Release/NotoSans-Regular");
            if (source == null) throw new InvalidOperationException("The licensed Noto Sans font is missing.");
            var font = TMP_FontAsset.CreateFontAsset(source);
            try
            {
                if (font == null || !font.TryAddCharacters("ӘәҒғҚқҢңӨөҰұҮүҺһІіЁё", out string missing))
                    throw new InvalidOperationException("The TMP atlas cannot render the required Cyrillic glyph set.");
            }
            finally
            {
                if (font != null) UnityEngine.Object.DestroyImmediate(font);
            }
            Debug.Log("Release locales, string tables and required TMP glyphs validated.");
        }
    }
}
