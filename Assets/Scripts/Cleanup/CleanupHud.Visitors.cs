using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceJunkCleaner
{
    /// <summary>떠돌이 손님 카드(12-26). 하단 패널 바로 위에 이름과 이야기 한 줄을 잠깐 보여 준다. 누를 수 없고 뒤의 조작을 막지 않는다.</summary>
    internal sealed partial class CleanupHud
    {
        private const float VisitorCardHeight = 84f;
        private const float VisitorFade = 0.3f;
        private CanvasGroup visitorCard;
        private Image visitorArt;
        private TextMeshProUGUI visitorName;
        private TextMeshProUGUI visitorStory;
        private float visitorLeft;

        public bool IsVisitorShowing => visitorLeft > 0f;

        private void BuildVisitorCard()
        {
            RectTransform card = AddFrame("Visitor card", safeAreaRoot);
            card.anchorMin = Vector2.zero;
            card.anchorMax = new Vector2(1f, 0f);
            visitorCard = card.gameObject.AddComponent<CanvasGroup>();
            visitorCard.blocksRaycasts = false;
            visitorArt = CollectionImage("Visitor art", card);
            RectTransform art = visitorArt.rectTransform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0f, 0.5f);
            art.sizeDelta = new Vector2(76f, 66f);
            art.anchoredPosition = new Vector2(14f, 0f);
            visitorName = AddLabel(card, "", 17, Gold, TextAlignmentOptions.Left, 1f, -38f, -12f, bold: true);
            visitorStory = AddLabel(card, "", 17, Color.white, TextAlignmentOptions.Left, 1f, -70f, -40f);
            visitorStory.enableAutoSizing = true;
            visitorStory.fontSizeMin = 13f;
            visitorStory.fontSizeMax = 17f;
            foreach (TextMeshProUGUI label in new[] { visitorName, visitorStory })
            {
                label.rectTransform.offsetMin = new Vector2(104f, label.rectTransform.offsetMin.y);
                label.rectTransform.offsetMax = new Vector2(-14f, label.rectTransform.offsetMax.y);
            }
            visitorCard.gameObject.SetActive(false);
        }

        /// <summary>손님 카드를 seconds 동안 띄운다. story번째 이야기를 함께 적는다.</summary>
        public void ShowVisitor(int index, string text, int story, float seconds)
        {
            Visitor visitor = CleanupVisitors.All[index];
            visitorArt.sprite = CleanupArt.Visitor(index);
            visitorArt.enabled = visitorArt.sprite;
            visitorName.text = $"{visitor.Name}  <color=#A8C7DE>이야기 {story} / {visitor.Stories.Length}</color>";
            visitorStory.text = text;
            visitorLeft = seconds;
            visitorCard.alpha = 0f;
            visitorCard.gameObject.SetActive(true);
            PlaceVisitorCard();
        }

        public void HideVisitor() => visitorLeft = Mathf.Min(visitorLeft, VisitorFade);

        private void PlaceVisitorCard()
        {
            // 하단 패널을 접거나 펴도 바로 위에 붙는다.
            var rect = (RectTransform)visitorCard.transform;
            rect.offsetMin = new Vector2(24f, panel.offsetMax.y + 8f);
            rect.offsetMax = new Vector2(-24f, panel.offsetMax.y + 8f + VisitorCardHeight);
        }

        private void TickVisitor(float delta)
        {
            if (!visitorCard.gameObject.activeSelf)
                return;
            visitorLeft -= delta;
            if (visitorLeft <= 0f)
            {
                visitorLeft = 0f;
                visitorCard.gameObject.SetActive(false);
                return;
            }
            visitorCard.alpha = Mathf.Min(Mathf.MoveTowards(visitorCard.alpha, 1f, delta / VisitorFade), visitorLeft / VisitorFade);
            PlaceVisitorCard();
        }
    }
}
