using UnityEngine;
using NatureCalls.Camera;
using NatureCalls.Player;
using PlayerInput = NatureCalls.Input.PlayerInput;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.Pool;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;

namespace NatureCalls.Map
{
    public sealed class Playground : MonoBehaviour, IMessSink
    {
        public GameObject PlayerPrefab;
        public Transform[] Spawns;
        public CameraController Camera;
        public bool StartOffline = true;
        [Tooltip("Start the standard offline round when this scene is opened directly.")]
        [SerializeField] private bool startOfflineRoundOnDirectPlay;
        public Movement OfflinePlayer { get; private set; }
        private MapRules practiceRules;
        internal int? OfflineColor { get; private set; }
        internal bool SpacePractice => practiceRules != null;
        // A networked match spawns its players through the Lobby room instead.

        private void Awake()
        {
            MapRules.Bind(gameObject.scene);
            // Space practice ends the round before instantiating its player.
            OfflineColor = Match.OfflineColor;
            if (Archive.TutorialJourney.For(gameObject.scene)) gameObject.AddComponent<Archive.TutorialDirector>();
            else if (gameObject.scene.name is "Palace" or "Prison" or "SpaceMapV2Prototype")
                gameObject.AddComponent<Archive.ArchiveTracker>();
            if (MapRules.Current.Palace) ScatterSpawns();
            // Keep offline practice separate from the network preview.
            if (StartOffline && Match.Mode != MatchMode.Networked && !RuntimeMode.Dedicated &&
                gameObject.scene.path == MapCatalog.SpaceScene)
            {
                practiceRules = Instantiate(MapRules.Current);
                practiceRules.Round = RoundMode.None;
                practiceRules.Roles = practiceRules.RandomEvents = practiceRules.UrgeWaves = false;
                MapRules.Current = practiceRules;
            }
            // Must exist before Facilities indexes the scene, including on dedicated servers.
            if (MapRules.Current.Space && Match.Mode == MatchMode.Networked) SpaceVacuum.CreateNearTools();
            if (MapRules.Current.Space && Match.Mode == MatchMode.Networked) SpaceBrush.CreateNearTools();
            if (SpacePractice || MapRules.Current.Space) SpacePowerConsole.Install();
            FixtureSetup.Install(this);
            UI.Hud.Attach(this);
            MessSinkRegistry.Register(this);
            stableToilets = FindObjectsByType<Toilet>(FindObjectsSortMode.None).OrderBy(t => StablePath(t.transform), System.StringComparer.Ordinal).ToArray();
            droppingPool = CreateDroppingPool();
            if (RuntimeMode.Dedicated)
            {
                foreach (var camera in FindObjectsByType<UnityEngine.Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) camera.enabled = false;
                if (Camera != null) Camera.gameObject.SetActive(false);
            }
        }
        private void OnDestroy()
        {
            UI.Hud.Detach(this);
            MapRules.Unbind(gameObject.scene);
            MessSinkRegistry.Unregister(this);
            if (practiceRules != null) Destroy(practiceRules);
        }
        public int ToiletIndex(Toilet toilet) => System.Array.IndexOf(stableToilets, toilet);
        private static string StablePath(Transform node)
        {
            var path = string.Empty;
            for (; node != null; node = node.parent) path = "/" + node.name + "[" + node.GetSiblingIndex() + "]" + path;
            return path;
        }

        private void Start()
        {
            if (RuntimeMode.Dedicated) return;
            if (MapRules.Current.Space && Match.Mode == MatchMode.Networked)
            {
                gameObject.AddComponent<SpacePracticeHud>();
                return;
            }
            if (SpacePractice)
            {
                // Local prototype: keep the shared player and interactions without starting a versus round.
                Match.End();
                Practice();
                OfflinePlayer.GetComponent<PlayerInput>().SpacePractice = OfflinePlayer.gameObject.AddComponent<SpacePracticeNeeds>();
                OfflinePlayer.gameObject.AddComponent<SpaceDriftPose>();
                gameObject.AddComponent<SpacePracticeRound>();
                gameObject.AddComponent<SpacePracticeHud>();
                SpaceVacuum.CreateNearTools();
                SpaceBrush.CreateNearTools();
                return;
            }
            if (StartOffline && Match.Mode != MatchMode.Networked && LobbyRoom.Current == null)
            {
                if (startOfflineRoundOnDirectPlay) Match.BeginOfflineInCurrentScene();
                Practice();
            }
            Match.StartOfflineRound();
            if (Match.Mode == MatchMode.Offline && OfflinePlayer != null)
            {
                RoleRegistry.Clear();
                RoleRegistry.Set(OfflinePlayer, Map.MapRules.Current.Roles && (MatchDirector.ForceSaboteur || MatchDirector.CommandLineSaboteur) ? PlayerRole.Saboteur : PlayerRole.Keeper);
                OfflinePlayer.GetComponent<PlayerNeeds>()?.BeginRound(Random.value);
            }
        }
        private void Update()
        {
            if (SpacePractice || Archive.TutorialJourney.Playing) return;
            var needs = Match.Mode == MatchMode.Offline && OfflinePlayer != null ? OfflinePlayer.GetComponent<PlayerNeeds>() : null;
            if (Map.MapRules.Current.Versus && Match.Mode == MatchMode.Offline) Match.SetTidiness(MatchRules.Tidiness(DirtField.Total()));
            Match.Tick(Time.deltaTime);
        }

        public int DroppingCount => messes.Count(mess => mess != null && mess.Kind == MessKind.Dropping);
        private readonly List<Mess> messes = new();
        private Toilet[] stableToilets = System.Array.Empty<Toilet>();
        public IReadOnlyList<Mess> Messes => messes;
        private string localResult;
        public string LocalResult
        {
            get
            {
                if (localResult != null) return localResult;
                if (!OfflinePlayer) return "";
                var row = new Standing { Author = StoolOutput.AuthorOf(OfflinePlayer) };
                var result = Standings.Calculate(messes, new List<Standing> { row });
                return localResult = $"你的剩余面积  {result[0].Tiles * Footprint.TileArea:0.0000} m²";
            }
        }
        /// <summary>Online: the server-owned mess list (set by Network/Facilities while spawned). Offline: null, messes are local.</summary>
        public static System.Func<MessKind, Vector3, int, Movement, Portion, int> MessAuthority;
        public void Drop(Vector3 position) => AddMess(MessKind.Dropping, position);
        public int AddMess(MessKind kind, Vector3 position, int toiletIndex = -1) => AddMess(kind, position, toiletIndex, OfflinePlayer);
        public int AddMess(MessKind kind, Vector3 position, int toiletIndex, Movement source) =>
            AddPortion(kind, position, toiletIndex, source, default);

        public int AddPortion(MessKind kind, Vector3 position, int toiletIndex, Movement source, Portion portion)
        {
            if (kind == MessKind.None) return -1;
            if (kind == MessKind.DirtyToilet && messes.Any(m => m != null && m.Kind == kind && m.ToiletIndex == toiletIndex)) return -1;
            if (MessAuthority != null) return MessAuthority(kind, position, toiletIndex, source, portion);
            int index = messes.Count;
            var mess = droppingPool.Get().GetComponent<Mess>();
            mess.Configure(index, kind, position, toiletIndex, RoleRegistry.IsSaboteur(source));
            mess.SetSource(source);
            mess.SetPortion(portion, Mess.Now);
            if (kind == MessKind.Backflow && toiletIndex >= 0 && toiletIndex < stableToilets.Length) stableToilets[toiletIndex].SetBackflowShared(true);
            messes.Add(mess);
            MatchStats.Count(MatchStatKind.MessProduced);
            if (kind == MessKind.Accident) MatchStats.Count(MatchStatKind.Accident);
            if (kind == MessKind.Vomit) MatchStats.Count(MatchStatKind.Vomit);
            if (kind == MessKind.Backflow) MatchStats.Count(MatchStatKind.Backflow);
            return index;
        }
        public bool IsDirty(int toiletIndex) => messes.Any(m => m != null && m.Kind == MessKind.DirtyToilet && m.ToiletIndex == toiletIndex);
        public bool IsBackflow(int toiletIndex) => messes.Any(m => m != null && m.Kind == MessKind.Backflow && m.ToiletIndex == toiletIndex);
        /// <summary>Shows the shared mess at <paramref name="index"/> (MessKind.None removes it). Called by Network/Facilities for every list entry.</summary>
        public void ShowMess(int index, MessKind kind, Vector3 position, int toiletIndex, bool saboteurSource = false, Portion portion = default, double droppedAt = 0)
        {
            while (messes.Count <= index) messes.Add(null);
            if (kind == MessKind.None) { RemoveMess(index); return; }
            if (messes[index] == null) messes[index] = droppingPool.Get().GetComponent<Mess>();
            messes[index].Configure(index, kind, position, toiletIndex, saboteurSource);
            messes[index].SetPortion(portion, droppedAt);
            if (kind == MessKind.Backflow && toiletIndex >= 0 && toiletIndex < stableToilets.Length) stableToilets[toiletIndex].SetBackflowShared(true);
        }
        public void RemoveDropping(int index) => RemoveMess(index);
        /// <summary>The mess itself, or for a water puddle every puddle joined to it (closer than PuddleTrails.Link).</summary>
        public System.Collections.Generic.List<int> PuddleTrail(int index)
        {
            var found = new System.Collections.Generic.List<int>();
            if (index < 0 || index >= messes.Count || messes[index] == null) return found;
            found.Add(index);
            if (messes[index].Kind != MessKind.Puddle) return found;
            for (int i = 0; i < found.Count; i++)
            {
                var at = messes[found[i]].transform.position;
                for (int j = 0; j < messes.Count; j++)
                {
                    var other = messes[j];
                    if (other == null || other.Kind != MessKind.Puddle || found.Contains(j)) continue;
                    var p = other.transform.position;
                    if (new Vector2(p.x - at.x, p.z - at.z).magnitude < Facility.PuddleTrails.Link) found.Add(j);
                }
            }
            return found;
        }
        public readonly struct Cleaning
        {
            public readonly int Index;
            public readonly Author Cleaner;
            public readonly Portion Portion;
            public Cleaning(int index, Author cleaner, Portion portion)
            {
                Index = index;
                Cleaner = cleaner;
                Portion = portion;
            }
        }

        /// <summary>Authority only, once per removed deposit. Item/task rewards subscribe per round.</summary>
        public event System.Action<Cleaning> Cleaned;

        public bool Clean(int index, Movement player)
        {
            if (Match.Frozen || index < 0 || index >= messes.Count || !messes[index] || !messes[index].CanClean(player)) return false;
            if (MapRules.Current.Prison && messes[index].Portion.Present) return Prison.Current.Clean(messes[index], player);
            var at = messes[index].transform.position;
            var held = Item.FindInSlot(player, player.ActiveHand);
            var scraper = PalaceItem.IsScraper(held) ? (PalaceItem)held : null;
            if (!FinishCleaning(messes[index], player, scraper)) return false;
            if (held) Archive.ArchiveTracker.Report(player, Archive.ArchiveTracker.Key(held));
            if (scraper)
            {
                // The blade lifts everything around it, wet or dry, not one patch of a long spill.
                for (int i = messes.Count - 1; i >= 0; i--)
                    if (messes[i] is { } near && near && near.Portion.Present && Mathf.Abs(near.transform.position.y - at.y) < .6f && (near.transform.position - at).sqrMagnitude <= PalaceItem.ScrapeRadius * PalaceItem.ScrapeRadius)
                        FinishCleaning(near, player, true);
                scraper.Wear(player);
            }
            return true;
        }

        /// <summary>Authority only: a deposit gets another owner or another age.</summary>
        internal void ChangeMess(int index, Portion portion, double droppedAt)
        {
            if (index < 0 || index >= messes.Count || !messes[index]) return;
            if (Facilities.Current is { IsSpawned: true } server) server.ChangeMess(index, portion, droppedAt);
            else messes[index].SetPortion(portion, droppedAt);
        }

        internal bool FinishCleaning(Mess mess, Movement player, bool scraping = false)
        {
            if (Match.Frozen || !mess || mess.Dry && !scraping || !player) return false;
            int index = mess.Index;
            if (index < 0 || index >= messes.Count || messes[index] != mess) return false;
            var server = Facilities.Current;
            if (server && server.IsSpawned && !server.IsServer) return false;
            var removed = new Cleaning(index, StoolOutput.AuthorOf(player), mess.Portion);
            foreach (var id in PuddleTrail(index))
            {
                if (server && server.IsSpawned) server.RemoveMess(id);
                else RemoveMess(id);
            }
            if (messes[index] != null) return false;
            if (removed.Portion.Present)
            {
                Archive.ArchiveTracker.Report(player, "area", removed.Portion.Area);
                Cleaned?.Invoke(removed);
            }
            return true;
        }

        public void RemoveMess(int index)
        {
            if (index < 0 || index >= messes.Count || messes[index] == null) return;
            if (messes[index].Kind == MessKind.Backflow && messes[index].ToiletIndex >= 0)
            {
                if (messes[index].ToiletIndex < stableToilets.Length) stableToilets[messes[index].ToiletIndex].SetBackflowShared(
                    messes.Any(other => other && other.Index != index && other.Kind == MessKind.Backflow && other.ToiletIndex == messes[index].ToiletIndex));
            }
            droppingPool.Release(messes[index].gameObject);
            messes[index] = null;
        }
        private ObjectPool<GameObject> droppingPool;
        private ObjectPool<GameObject> CreateDroppingPool() => new(
            createFunc: () =>
            {
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                // Destroy waits for the end of the frame. Until then this would be a solid ball at the map's origin.
                ball.GetComponent<Collider>().enabled = false;
                Destroy(ball.GetComponent<Collider>());
                ball.AddComponent<Mess>();
                ball.transform.SetParent(transform, true);
                return ball;
            },
            actionOnGet: ball => ball.SetActive(true),
            actionOnRelease: ball => ball.SetActive(false),
            actionOnDestroy: Destroy,
            defaultCapacity: 8);
        // Sample the actual floor slabs, so each room has a chance regardless of its area.
        internal void ScatterSpawns()
        {
            if (Spawns == null || Spawns.Length == 0) return;
            Physics.SyncTransforms();
            var floors = FindObjectsByType<BoxCollider>(FindObjectsSortMode.None)
                .Where(c => c.name == "Floor" && c.gameObject.scene == gameObject.scene &&
                    c.enabled && !c.isTrigger && c.bounds.size.x > 1.6f && c.bounds.size.z > 1.6f).ToArray();
            int count = 0;
            for (int i = 0; i < floors.Length && count < Spawns.Length; i++)
            {
                int j = Random.Range(i, floors.Length);
                (floors[i], floors[j]) = (floors[j], floors[i]);
                var b = floors[i].bounds;
                for (int attempt = 0; attempt < 32; attempt++)
                {
                    var p = new Vector3(Random.Range(b.min.x + .75f, b.max.x - .75f), b.max.y + .04f,
                        Random.Range(b.min.z + .75f, b.max.z - .75f));
                    if (Physics.CheckCapsule(p + Vector3.up * .5f, p + Vector3.up * 1.65f, .47f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (Spawns.Take(count).Any(t => (t.position - p).sqrMagnitude < 2.25f)) continue;
                    var facing = Vector3.ProjectOnPlane(b.center - p, Vector3.up);
                    Spawns[count++].SetPositionAndRotation(p, facing.sqrMagnitude < .01f
                        ? Quaternion.identity : Quaternion.LookRotation(facing));
                    break;
                }
            }
        }

        public void Practice()
        {
            if (RuntimeMode.Dedicated) return;
            StopPractice();
            if (MapRules.Current.Palace) ScatterSpawns();
            var compartment = gameObject.scene.path == Match.DressingRoomScenePath ? LobbySpawnPoint.ForSlot(0) : null;
            var spawn = compartment != null ? compartment.transform : Spawns[0];
            var instance = Instantiate(PlayerPrefab, spawn.position, spawn.rotation);
            instance.name = "Local practice player";
            OfflinePlayer = instance.GetComponent<Movement>();
            OfflinePlayer.SetControl(true);
            if (compartment != null) OfflinePlayer.SetPitch(27f);
            var playerInput = instance.GetComponent<PlayerInput>();
            playerInput.CaptureMouse = true;
            playerInput.enabled = true;
            var appearance = instance.GetComponent<PlayerAppearance>();
            appearance.SetBodyType(LocalProfile.BodyType);
            if (OfflineColor is int color) appearance.ApplyIdentityColor(LobbyPalette.ColorOf(color));
            else if (appearance.Catalog != null) appearance.ApplyOutfit(appearance.Catalog.Clamp(LocalProfile.OutfitIndex));
            Camera.Bind(OfflinePlayer);
            GameplayLog.Ready(OfflinePlayer);
        }
        public void StopPractice()
        {
            Camera.Unbind();
            if (OfflinePlayer != null)
            {
                // NGO scans active objects when starting a host; Destroy is deferred.
                OfflinePlayer.gameObject.SetActive(false);
                Destroy(OfflinePlayer.gameObject);
            }
            OfflinePlayer = null;
            PlayerInput.Unlock();
        }
    }
}
