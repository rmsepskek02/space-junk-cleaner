using UnityEngine;

namespace SpaceJunkCleaner
{
    /// <summary>
    /// 게임 화면에 쓰는 스프라이트 묶음. 비어 있는 항목은 기존 도형으로 그린다.
    /// 스프라이트 원본은 ArtSource/Sprites의 SVG이며 Assets/Art/Sprites에 PNG로 렌더링한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Space Junk Cleaner/Cleanup Art", fileName = "CleanupArt")]
    internal sealed class CleanupArt : ScriptableObject
    {
        [SerializeField] private Sprite debrisLight;
        [SerializeField] private Sprite debrisMetal;
        [SerializeField] private Sprite debrisHeavy;
        [SerializeField] private Sprite robotBody;
        [SerializeField] private Sprite robotThruster;
        [SerializeField] private Sprite fxShard;
        [SerializeField] private Sprite fxBurst;
        [SerializeField] private Sprite fxBeam;
        [SerializeField] private Sprite fxMuzzle;
        [SerializeField] private Sprite fxImpact;
        [SerializeField] private Sprite fxSpark;

        private static CleanupArt instance;
        private static bool loaded;

        public static Sprite RobotBody => Instance ? Instance.robotBody : null;
        public static Sprite RobotThruster => Instance ? Instance.robotThruster : null;
        public static Sprite FxShard => Instance ? Instance.fxShard : null;
        public static Sprite FxBurst => Instance ? Instance.fxBurst : null;
        public static Sprite FxBeam => Instance ? Instance.fxBeam : null;
        public static Sprite FxMuzzle => Instance ? Instance.fxMuzzle : null;
        public static Sprite FxImpact => Instance ? Instance.fxImpact : null;
        public static Sprite FxSpark => Instance ? Instance.fxSpark : null;

        private static CleanupArt Instance
        {
            get
            {
                if (!loaded)
                {
                    instance = Resources.Load<CleanupArt>("CleanupArt");
                    loaded = true;
                }
                return instance;
            }
        }

        public static Sprite Debris(CleanupBalance.DebrisKind kind)
        {
            if (!Instance)
                return null;
            return kind switch
            {
                CleanupBalance.DebrisKind.Light => instance.debrisLight,
                CleanupBalance.DebrisKind.Metal => instance.debrisMetal,
                _ => instance.debrisHeavy
            };
        }
    }
}
