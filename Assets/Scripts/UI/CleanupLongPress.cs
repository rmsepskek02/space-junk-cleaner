using UnityEngine;
using UnityEngine.EventSystems;

namespace SpaceJunkCleaner
{
    /// <summary>누른 채 Seconds초가 지나면 한 번 Held를 부른다. 손을 떼거나 밖으로 나가면 처음부터 다시 잰다.</summary>
    internal sealed class CleanupLongPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float Seconds = 2f;
        public System.Action Held;
        private float pressedAt = -1f;

        public void OnPointerDown(PointerEventData eventData) => pressedAt = Time.unscaledTime;
        public void OnPointerUp(PointerEventData eventData) => pressedAt = -1f;
        public void OnPointerExit(PointerEventData eventData) => pressedAt = -1f;

        private void Update()
        {
            if (pressedAt < 0f || Time.unscaledTime - pressedAt < Seconds)
                return;
            pressedAt = -1f;
            Held?.Invoke();
        }
    }
}
