using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace Yamamoto.Integration
{
    internal static class CanteraFonts
    {
        // うつくし明朝体では、登録はあるのに絵が空で、何も表示されない文字。
        private const string BlankCharacters = "©®²·áäéö–—€";

        private static TMP_FontAsset body;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            // Domain Reload 無効でも、登録は1回。シーンを往復してもアトラスを再利用する。
            SceneManager.sceneLoaded -= Apply;
            SceneManager.sceneLoaded += Apply;
            body = null;
        }

        private static TMP_FontAsset Load(TMP_FontAsset fallback)
        {
            // 未加工の書体を同梱し、利用者が元のIPAex明朝に戻せるようにする。
#if UNITY_EDITOR
            var root = Path.Combine(Application.dataPath, "AssetStoreTools/CanteraUI/Submission");
#else
            var root = Directory.GetParent(Application.dataPath).FullName;
#endif
            string normal = Path.Combine(root, "Fonts", "UtsukushiFONT.otf");
            string original = Path.Combine(root, "Fonts", "ipaexm.ttf");
            bool requestOriginal = File.Exists(Path.Combine(root, "UseIPAex.txt"));
            string path = requestOriginal || !File.Exists(normal) ? original : normal;
            if (!File.Exists(path)) path = normal;
            // 両方ない場合はシーンに設定済みのNoto Sans JPをそのまま使用する。
            if (!File.Exists(path)) return null;

            var asset = TMP_FontAsset.CreateFontAsset(path, 0, 72, 7, GlyphRenderMode.SDFAA, 1024, 1024);
            if (!asset) return null;
            asset.name = asset.faceInfo.familyName;
            asset.material.name = asset.name + " Material";
            asset.material.SetFloat("_FaceDilate", 0.085f);
            asset.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
            FillBlanks(asset, fallback);
            Debug.Log("UI font: " + asset.name);
            return asset;
        }

        // 絵が空の文字だけ、Noto Sans JPの文字で表示する。
        private static void FillBlanks(TMP_FontAsset asset, TMP_FontAsset fallback)
        {
            foreach (char c in BlankCharacters)
            {
                bool hasShape = asset.HasCharacter(c, false, true) &&
                                asset.characterLookupTable[c].glyph.metrics.width > 0;
                if (!hasShape && fallback.HasCharacter(c, false, true))
                    asset.characterLookupTable[c] = fallback.characterLookupTable[c];
            }
        }

        private static void Apply(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "TitleScene" && scene.name != "GameScene" && scene.name != "ResultScene") return;

            // Awakeで作るランキングと非表示ページも対象。Startで複製するスコアは元の書体を引き継ぐ。
            bool tried = false;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!text.font || text.font.name != "NotoSansJP-Medium SDF") continue;
                if (!body && !tried)
                {
                    tried = true;
                    body = Load(text.font);
                    if (!body && scene.name == "TitleScene") Debug.Log("UI font: " + text.font.name);
                }
                if (body)
                {
                    text.font = body;
                    // 行送りが1emの明朝体に、説明文・HUDの2行目以降の余白を足す。
                    text.lineSpacing = Mathf.Max(text.lineSpacing, 20f);
                }
                if (text.name == "CountdownText")
                {
                    // 照準の上矢印を避け、空の明るい場所でも読める暗い縁を付ける。
                    text.rectTransform.anchoredPosition = new Vector2(0, body ? 158 : 180);
                    var material = text.fontMaterial;
                    material.EnableKeyword("UNDERLAY_ON");
                    material.SetColor("_UnderlayColor", new Color(0.025f, 0.012f, 0.055f, 0.92f));
                    material.SetFloat("_UnderlayDilate", 0.42f);
                    material.SetFloat("_UnderlayOffsetY", -0.14f);
                    material.SetFloat("_UnderlaySoftness", 0.18f);
                    text.UpdateMeshPadding();
                }
                if (body && text.name.StartsWith("Key "))
                {
                    // 長い操作名にもキー表示の左右に余白を残す。
                    text.fontSizeMax = text.fontSize;
                    text.fontSizeMin = text.fontSize * 0.85f;
                    text.enableAutoSizing = true;
                    text.margin = new Vector4(12, 0, 12, 0);
                }
            }
        }
    }
}
