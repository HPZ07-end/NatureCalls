using UnityEngine;
using UnityEngine.SceneManagement;

namespace NatureCalls.Map
{
    public enum BodyControl { Classic, Gait }
    public enum ToiletingMode { Simple, Full }
    public enum PlumbingMode { Legacy, Network }
    public enum RoundMode { Versus, Palace, None, Prison, Space }

    [CreateAssetMenu(menuName = "NatureCalls/Map Rules")]
    public sealed class MapRules : ScriptableObject
    {
        public BodyControl BodyControl;
        [Range(0, 2)] public float GaitDifficulty = 1;
        public bool PlayerPush;
        public Core.PrisonSettings PrisonSettings;
        public bool Space => Round == RoundMode.Space;
        public bool Prison => Round == RoundMode.Prison;
        public bool OverviewCamera, Clothing;
        public ToiletingMode Toileting;
        public PlumbingMode Plumbing;
        public RoundMode Round;
        public bool Roles = true, UrgeWaves = true, RandomEvents = true;
        public bool InteractionChoices, InteractionAudio;
        [Min(0)] public float NeedsRateScale = 1;

        internal bool UsesClothing => Clothing || Space;
        public bool Gait => BodyControl == BodyControl.Gait;
        public bool Full => Toileting == ToiletingMode.Full;
        public bool Network => Plumbing == PlumbingMode.Network;
        public bool Versus => Round == RoundMode.Versus;
        public bool Palace => Round == RoundMode.Palace;

        private static MapCatalog catalog;
        private static MapRules current;
        private static int sceneHandle;
        private static Scene gameplay;
        internal static void Bind(Scene scene) { gameplay = scene; current = null; }
        internal static void Unbind(Scene scene) { if (gameplay == scene) Bind(default); }
        private static Scene Scene => gameplay.IsValid() ? gameplay : SceneManager.GetActiveScene();

        public static MapRules Current
        {
            get
            {
                var scene = Scene;
                if (!current || scene.handle != sceneHandle)
                {
                    if (!catalog) catalog = Resources.Load<MapCatalog>("MapCatalog");
                    Current = catalog.Resolve(scene.path);
                }
                return current;
            }
            set { current = value; sceneHandle = Scene.handle; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRules() { current = null; catalog = null; gameplay = default; }
    }
}
