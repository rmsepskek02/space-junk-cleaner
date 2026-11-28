using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 잔해 파괴 섬광·파편과 고철 숫자 연출. 객체를 미리 만들어 재사용하며 게임 규칙에는 관여하지 않는다.
    /// </summary>
    internal sealed class CleanupEffects : MonoBehaviour
    {
        private const int ShardsPerBreak = 7;
        private const float ShardLife = 0.5f;
        private const float BurstLife = 0.18f;
        private const float PopupLife = 0.8f;
        private const float PopupRise = 0.7f;
        private const int ShardOrder = 4;
        private const int BurstOrder = 5;
        private const int PopupOrder = 9;
        private static readonly Color PopupColor = new(0.43f, 1f, 0.85f);

        private readonly List<Particle> active = new();
        private readonly Stack<SpriteRenderer> freeShards = new();
        private readonly Stack<SpriteRenderer> freeBursts = new();
        private readonly List<Popup> popups = new();
        private readonly Stack<TextMeshPro> freePopups = new();
        private Sprite shardSprite;
        private Sprite burstSprite;

        public int ActiveCount => active.Count + popups.Count;

        private struct Particle
        {
            public SpriteRenderer View;
            public bool Burst;
            public Vector3 Velocity;
            public float Spin;
            public float Age;
            public float Life;
            public float Scale;
            public Color Color;
        }

        private struct Popup
        {
            public TextMeshPro Label;
            public Vector3 Origin;
            public float Age;
        }

        private void Awake()
        {
            shardSprite = CleanupArt.FxShard;
            burstSprite = CleanupArt.FxBurst;
        }

        public void PlayBreak(Vector3 position, CleanupBalance.DebrisKind kind)
        {
            (Color main, Color accent) = kind switch
            {
                CleanupBalance.DebrisKind.Light => (new Color(0.74f, 0.84f, 0.9f), new Color(0.24f, 0.36f, 0.58f)),
                CleanupBalance.DebrisKind.Metal => (new Color(0.58f, 0.66f, 0.88f), new Color(0.36f, 0.42f, 0.66f)),
                _ => (new Color(1f, 0.6f, 0.3f), new Color(0.98f, 0.8f, 0.32f))
            };

            if (burstSprite)
            {
                SpriteRenderer burst = Take(freeBursts, "Break burst", burstSprite, BurstOrder);
                Color glow = Color.Lerp(main, Color.white, 0.5f);
                active.Add(new Particle { View = burst, Burst = true, Life = BurstLife, Scale = 1.6f, Color = glow });
                Place(burst, position, 0f, 0f, glow);
            }

            if (!shardSprite)
                return;
            float offset = Random.value * 360f;
            for (int i = 0; i < ShardsPerBreak; i++)
            {
                float angle = (offset + i * 360f / ShardsPerBreak + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                Color color = i % 3 == 0 ? accent : main;
                float scale = Random.Range(0.55f, 1f);
                SpriteRenderer shard = Take(freeShards, "Break shard", shardSprite, ShardOrder);
                active.Add(new Particle
                {
                    View = shard,
                    Velocity = direction * Random.Range(1.6f, 2.8f),
                    Spin = Random.Range(-540f, 540f),
                    Life = ShardLife * Random.Range(0.8f, 1.1f),
                    Scale = scale,
                    Color = color
                });
                Place(shard, position + direction * 0.12f, Random.value * 360f, scale, color);
            }
        }

        public void PlayScrap(Vector3 position, int amount)
        {
            TextMeshPro label = freePopups.Count > 0 ? freePopups.Pop() : CreatePopup();
            label.text = $"+{amount}";
            label.color = PopupColor;
            label.transform.position = position;
            label.transform.localScale = Vector3.one;
            label.gameObject.SetActive(true);
            popups.Add(new Popup { Label = label, Origin = position });
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Particle p = active[i];
                p.Age += delta;
                float t = p.Age / p.Life;
                if (t >= 1f)
                {
                    p.View.gameObject.SetActive(false);
                    (p.Burst ? freeBursts : freeShards).Push(p.View);
                    active.RemoveAt(i);
                    continue;
                }

                Transform view = p.View.transform;
                if (p.Burst)
                {
                    view.localScale = Vector3.one * Mathf.Lerp(0.5f, p.Scale, 1f - (1f - t) * (1f - t));
                }
                else
                {
                    p.Velocity *= 1f - 3.5f * delta;
                    view.position += p.Velocity * delta;
                    view.Rotate(0f, 0f, p.Spin * delta);
                    view.localScale = Vector3.one * (p.Scale * (1f - 0.4f * t));
                }

                Color color = p.Color;
                color.a = 1f - t * t;
                p.View.color = color;
                active[i] = p;
            }

            for (int i = popups.Count - 1; i >= 0; i--)
            {
                Popup popup = popups[i];
                popup.Age += delta;
                float t = popup.Age / PopupLife;
                if (t >= 1f)
                {
                    popup.Label.gameObject.SetActive(false);
                    freePopups.Push(popup.Label);
                    popups.RemoveAt(i);
                    continue;
                }

                float rise = 1f - (1f - t) * (1f - t);
                popup.Label.transform.position = popup.Origin + new Vector3(0f, 0.25f + PopupRise * rise, 0f);
                float pop = t < 0.15f ? Mathf.Lerp(0.6f, 1.15f, t / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Min(1f, (t - 0.15f) / 0.15f));
                popup.Label.transform.localScale = Vector3.one * pop;
                Color color = PopupColor;
                color.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                popup.Label.color = color;
                popups[i] = popup;
            }
        }

        private SpriteRenderer Take(Stack<SpriteRenderer> pool, string label, Sprite sprite, int order)
        {
            if (pool.Count > 0)
                return pool.Pop();
            var view = new GameObject(label).AddComponent<SpriteRenderer>();
            view.transform.SetParent(transform, false);
            view.sprite = sprite;
            view.sortingOrder = order;
            return view;
        }

        private static void Place(SpriteRenderer view, Vector3 position, float rotation, float scale, Color color)
        {
            view.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, rotation));
            view.transform.localScale = Vector3.one * scale;
            view.color = color;
            view.gameObject.SetActive(true);
        }

        private TextMeshPro CreatePopup()
        {
            var label = new GameObject("Scrap popup").AddComponent<TextMeshPro>();
            label.transform.SetParent(transform, false);
            label.font = UiFonts.BoldOutline;
            label.fontSize = 4.2f;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(2f, 1f);
            label.sortingOrder = PopupOrder;
            return label;
        }
    }
}
