using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// UI 로봇 미리보기(12-14). 오라(뒤, 몸체의 두 배 크기) · 색상 몸체 · 무늬 · 문양을 겹쳐 그린다.
    /// 시작 화면, 외형 탭, 상점이 함께 쓴다. 오라는 천천히 숨 쉬듯 커졌다 작아진다.
    /// </summary>
    internal sealed class CleanupRobotPreview
    {
        private readonly RectTransform root;
        private readonly Image aura;
        private readonly Image body;
        private readonly Image pattern;
        private readonly Image emblem;

        public RectTransform Root => root;

        public CleanupRobotPreview(Transform parent, float size)
        {
            root = new GameObject("Robot preview", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.sizeDelta = new Vector2(size, size);
            aura = Layer("Aura", size * 2f);
            body = Layer("Body", size);
            pattern = Layer("Pattern", size);
            emblem = Layer("Emblem", size);
        }

        private Image Layer(string name, float size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(root, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>네 가지 외형을 입힌다. null인 종류는 기본 외형이다.</summary>
        public void Dress(CosmeticItem color, CosmeticItem emblemItem, CosmeticItem patternItem, CosmeticItem auraItem)
        {
            Set(body, CleanupArt.Cosmetic(color ?? CleanupCosmetics.Default(CosmeticKind.Color)) ?? CleanupArt.RobotBody);
            Set(emblem, CleanupArt.Cosmetic(emblemItem));
            Set(pattern, CleanupArt.Cosmetic(patternItem));
            Set(aura, CleanupArt.Cosmetic(auraItem));
        }

        public void Dress(CleanupWardrobe wardrobe, int bestStage) => Dress(
            wardrobe.Worn(CosmeticKind.Color, bestStage), wardrobe.Worn(CosmeticKind.Emblem, bestStage),
            wardrobe.Worn(CosmeticKind.Pattern, bestStage), wardrobe.Worn(CosmeticKind.Aura, bestStage));

        /// <summary>한 종류만 바꿔 입힌다(상점 입어 보기).</summary>
        public void Wear(CosmeticItem item)
        {
            Image layer = item.Kind switch
            {
                CosmeticKind.Color => body,
                CosmeticKind.Emblem => emblem,
                CosmeticKind.Pattern => pattern,
                _ => aura
            };
            Sprite sprite = CleanupArt.Cosmetic(item);
            Set(layer, item.Kind == CosmeticKind.Color && !sprite ? CleanupArt.RobotBody : sprite);
        }

        private static void Set(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.enabled = sprite;
        }

        /// <summary>오라를 숨 쉬듯 움직인다. 매 프레임 부른다.</summary>
        public void Animate(float time)
        {
            if (!aura.enabled)
                return;
            aura.rectTransform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(time * 2.2f));
            aura.rectTransform.localRotation = Quaternion.Euler(0f, 0f, time * 6f);
        }
    }
}
