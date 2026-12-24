using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

// Unity would rather draw letters during play, which is just what went wrong here.
#pragma warning disable CS0618

namespace KaijuBeatCity.EditorTools
{
    /// <summary>
    /// Makes the game's font: one picture that already holds every letter the game shows. Without it
    /// Unity draws letters during play from a font it borrows from Windows, and that sometimes went
    /// wrong at the start: letters were missing or huge.
    /// </summary>
    public static class FontBuilder
    {
        const string Source = "Assets/UI/Fonts/LiberationSans.ttf";
        const string Target = "Assets/UI/Fonts/GameFont.asset";
        const string TextSettings = "Assets/UI/Fonts/GameTextSettings.asset";
        const string Theme = "Assets/UI/GameTheme.tss";
        const string Extra = "\u00a0\u2013\u2014\u2018\u2019\u201c\u201d\u2026\u2022\u00d7\u20ac\u00a3\u00e9\u00e8\u00fc\u00f6\u00e4\u00f1";
        const int LetterSize = 80, Margin = 24, Width = 2048, Height = 1024;

        [MenuItem("Kaiju Beat City/Rebuild font")]
        public static void Rebuild()
        {
            var letters = new StringBuilder(Extra);
            for (char c = ' '; c <= '~'; c++)
            {
                letters.Append(c);
            }
            var font = AssetDatabase.LoadAssetAtPath<Font>(Source);
            FontAsset made = FontAsset.CreateFontAsset(font, LetterSize, Margin, GlyphRenderMode.SDFAA, Width, Height, AtlasPopulationMode.Dynamic, false);
            if (!made.TryAddCharacters(letters.ToString(), out string missing) && !string.IsNullOrEmpty(missing))
            {
                Debug.LogWarning($"The font has no picture for: {missing}");
            }
            // From here on it is a fixed picture, and nothing is drawn during play.
            made.atlasPopulationMode = AtlasPopulationMode.Static;
            made.name = "GameFont";
            made.atlasTexture.name = "GameFont letters";
            made.material.name = "GameFont material";

            AssetDatabase.DeleteAsset(Target);
            AssetDatabase.CreateAsset(made, Target);
            AssetDatabase.AddObjectToAsset(made.atlasTexture, made);
            AssetDatabase.AddObjectToAsset(made.material, made);
            EditorUtility.SetDirty(made);
            var settings = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(TextSettings);
            settings.defaultFontAsset = made;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(Theme, ImportAssetOptions.ForceUpdate);
            Debug.Log($"Font ready: {made.characterTable.Count} letters.");
        }
    }
}
