using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 글자 안에 넣는 재화 아이콘(12-15 지갑·재화 아이콘). UiArt의 셀·조각 아이콘으로 TMP 스프라이트 에셋을 실행 중에 만들고
    /// &lt;sprite name="cell"&gt; 태그로 지갑 줄·가격·구매 버튼·프리미엄 줄에 같은 모양으로 보인다.
    /// 아이콘 높이는 글꼴의 윗선 높이에 맞춰져 글자 크기를 따라간다. 그림이 없으면(테스트 등) 이름 글자로 대신한다.
    /// </summary>
    internal static class UiIcons
    {
        private static TMP_SpriteAsset asset;
        private static bool built;

        /// <summary>에너지 셀 아이콘 태그(그림이 없으면 "셀 ").</summary>
        public static string Cell => Tag("cell", "셀 ");
        /// <summary>외형 조각 아이콘 태그(그림이 없으면 "조각 ").</summary>
        public static string Fragment => Tag("fragment", "조각 ");

        /// <summary>아이콘 + 숫자(셀 1,234). 숫자 앞에 좁은 간격을 둔다.</summary>
        public static string Cells(int amount) => $"{Cell}<space=0.15em>{CleanupNumber.Format(amount)}";
        public static string Fragments(int amount) => $"{Fragment}<space=0.15em>{CleanupNumber.Format(amount)}";

        // 고철·연구 칩·무기 부품도 수량과 함께 보일 때는 아이콘으로 쓴다(12-15 아이콘 통일). 설명 문장 속 이름은 글자로 둔다.
        /// <summary>고철 아이콘 태그(그림이 없으면 "고철 ").</summary>
        public static string Scrap => Tag("scrap", "고철 ");
        /// <summary>칩 아이콘 태그(그림이 없으면 "칩 "). 연구 칩과 적립 칩이 같은 그림이고 적립 칩은 앞에 "적립"을 붙인다.</summary>
        public static string Chip => Tag("chip", "칩 ");
        /// <summary>무기 부품 아이콘 태그(그림이 없으면 "부품 ").</summary>
        public static string Part => Tag("parts", "부품 ");

        /// <summary>아이콘 + 수(줄임 표기). plus면 "+N".</summary>
        public static string Scraps(double amount, bool plus = false) => Amount(Scrap, amount, plus);
        public static string Chips(double amount, bool plus = false) => Amount(Chip, amount, plus);
        public static string Parts(double amount, bool plus = false) => Amount(Part, amount, plus);
        public static string RunChips(double amount, bool plus = false) => "적립 " + Chips(amount, plus);

        private static string Amount(string icon, double amount, bool plus) =>
            $"{icon}<space=0.15em>{(plus ? "+" : "")}{CleanupNumber.Format(amount)}";

        /// <summary>코드로 만드는 TMP 라벨에 붙이는 스프라이트 에셋. 그림이 없으면 null.</summary>
        public static TMP_SpriteAsset Asset
        {
            get
            {
                if (!built)
                {
                    built = true;
                    asset = Build();
                }
                return asset;
            }
        }

        private static string Tag(string name, string fallback) => Asset ? $"<sprite name=\"{name}\">" : fallback;

        private static TMP_SpriteAsset Build()
        {
            var icons = new List<(string Name, Sprite Sprite)>
            {
                ("cell", UiArt.IconCell), ("fragment", UiArt.IconFragment),
                ("scrap", UiArt.IconScrap), ("chip", UiArt.IconChip), ("parts", UiArt.IconParts)
            };
            if (icons.Exists(icon => !icon.Sprite))
                return null;
            Material baseMaterial = TMP_Settings.defaultSpriteAsset ? TMP_Settings.defaultSpriteAsset.material : null;
            Shader shader = baseMaterial ? baseMaterial.shader : Shader.Find("TextMeshPro/Sprite");
            if (!shader)
                return null;

            // 그림마다 텍스처가 달라 아이콘 하나에 에셋 하나를 만들고 첫 에셋의 대체 목록으로 잇는다.
            TMP_SpriteAsset first = null;
            foreach ((string name, Sprite sprite) in icons)
            {
                TMP_SpriteAsset single = Single(name, sprite, shader);
                if (!first)
                {
                    first = single;
                    first.fallbackSpriteAssets = new List<TMP_SpriteAsset>();
                }
                else
                    first.fallbackSpriteAssets.Add(single);
            }
            return first;
        }

        private static TMP_SpriteAsset Single(string name, Sprite sprite, Shader shader)
        {
            var single = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            single.name = $"Icon {name}";
            single.hideFlags = HideFlags.DontSave;
            single.spriteSheet = sprite.texture;
            var material = new Material(shader) { name = $"Icon {name} material", hideFlags = HideFlags.DontSave };
            material.SetTexture(ShaderUtilities.ID_MainTex, sprite.texture);
            single.material = material;
            Rect rect = sprite.textureRect;
            // 구형 목록(spriteInfoList)으로 채우면 UpdateLookupTables가 새 표로 옮긴다(버전 값이 내부 전용이라 이 길을 쓴다).
            // 아래쪽 12%를 글자 기준선 밑으로 내려 한글 글자 가운데에 맞춘다.
            single.spriteInfoList = new List<TMP_Sprite>
            {
                new()
                {
                    id = 0, name = name, hashCode = TMP_TextUtilities.GetSimpleHashCode(name), unicode = 0,
                    x = rect.x, y = rect.y, width = rect.width, height = rect.height,
                    xOffset = 0f, yOffset = rect.height * 0.88f, xAdvance = rect.width * 1.05f, scale = 1.1f,
                    pivot = new Vector2(0.5f, 0.5f), sprite = sprite,
                }
            };
            bool logging = Debug.unityLogger.logEnabled;
            Debug.unityLogger.logEnabled = false; // 옮길 때 남기는 "Upgrading sprite asset" 로그를 숨긴다.
            try
            {
                single.UpdateLookupTables();
            }
            finally
            {
                Debug.unityLogger.logEnabled = logging;
            }
            return single;
        }
    }
}
