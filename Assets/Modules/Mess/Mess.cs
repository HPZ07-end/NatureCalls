using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;
namespace NatureCalls.Facility
{
    public sealed class Mess : MonoBehaviour, IDirtSource
    {
        public bool Rinsed { get; private set; }
        public static System.Action<int,bool> RinseAuthority;
        public void Rinse(bool value = true) { if (RinseAuthority != null) RinseAuthority(Index,value); else Rinsed=value; }
        public void ApplyRinse(bool value) => Rinsed=value;
        public static double Now => Unity.Netcode.NetworkManager.Singleton is { IsListening: true } manager
            ? manager.ServerTime.Time : Time.timeAsDouble;
        public Portion Portion { get; private set; }
        public double DroppedAt { get; private set; }
        public float Dryness => Portion.Present ? Mathf.Clamp01((float)(Now - DroppedAt) / Core.Portion.DrySeconds) : 0;
        public float Radius => Mathf.Sqrt(Portion.Area / Mathf.PI);
        public bool Dry => Dryness >= 1;

        public void SetPortion(Portion portion, double time)
        {
            Portion = portion;
            DroppedAt = time;
            if (!TryGetComponent<MessLook>(out var look) || !look.Look) return;
            look.Tint(portion);
            if (!portion.Present) return;
            var model = look.Look;
            if (!model.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return;
            var size = filter.sharedMesh.bounds.size;
            float diameter = Mathf.Max(size.x, size.z);
            if (diameter <= .001f) return;
            // The splat's droplets reach its bounds. Along a trail its body has to meet the next one.
            float scale = 2 * Radius / diameter * (portion.Trail ? 1.55f : 1);
            model.transform.localScale = new Vector3(scale, model.transform.localScale.y, scale);
        }

        public float SlowRadius => 2f * Radius;
        public bool Slows(Author author, Vector3 feet)
        {
            var delta = feet - transform.position;
            return Portion.Present && !Portion.Author.Equals(author) && Mathf.Abs(delta.y) < 1f &&
                delta.x * delta.x + delta.z * delta.z <= SlowRadius * SlowRadius;
        }

        public bool Excludes(Author author, Vector3 position)
        {
            if (!Portion.Present || Portion.Author.Equals(author)) return false;
            var delta = position - transform.position;
            return Mathf.Abs(delta.y) < 1 && new Vector2(delta.x, delta.z).magnitude < Radius;
        }

        public float CleaningSeconds => Dry ? Mop.ScrapeSeconds : Portion.Present ? Portion.CleaningTime((float)(Now - DroppedAt)) : !Map.MapRules.Current.Network ? NeedsRules.CleaningSeconds : Kind == MessKind.Puddle ? 1.5f : Kind == MessKind.Backflow ? 4f : 3f;
        /// <summary>Prison: seconds already mopped, so that whoever takes the mop over goes on from there.</summary>
        internal float Work;
        public int Index { get; private set; }
        public MessKind Kind { get; private set; }
        public int ToiletIndex { get; private set; }
        public bool SaboteurSource { get; private set; }
        public Vector3 DirtPosition => transform.position;
        public float DirtWeight => MatchWeight(Kind) * (SaboteurSource ? .3f : 1f);
        private static float MatchWeight(MessKind kind) => kind switch { MessKind.Accident => 2.5f, MessKind.Vomit => 1.8f, MessKind.Dropping => 1f, MessKind.DirtyToilet => .8f, MessKind.Backflow => 1.2f, MessKind.Puddle => .5f, _ => 0f };
        public void Configure(int index, MessKind kind, Vector3 position, int toiletIndex, bool saboteurSource = false)
        {
            Source = null; Portion = default; DroppedAt = 0;
            Rinsed = false;
            if (index != Index || kind != Kind) Work = 0;
            Index = index; Kind = kind; ToiletIndex = toiletIndex; SaboteurSource = saboteurSource;
            name = kind.ToString();
            transform.position = position + Vector3.up * (kind == MessKind.Puddle ? .015f : .11f);
            transform.localScale = kind == MessKind.Puddle || kind == MessKind.Backflow ? new Vector3(.8f, .025f, .8f) : Vector3.one * .22f;
            GetComponent<Renderer>().material.color = kind == MessKind.Dropping ? Color.black : kind == MessKind.Puddle ? Color.yellow : kind == MessKind.Backflow ? Color.magenta : new Color(.4f, .2f, .02f);
            DirtField.Register(this);
            MessLook.Apply(this, kind, position); // formal model, odour and slip by kind
        }
        private void OnEnable() => DirtField.Register(this);
        private void OnDisable() => DirtField.Unregister(this);

        public Movement Source { get; private set; }
        public void SetSource(Movement source) { Source = source; SaboteurSource = source != null && RoleRegistry.IsSaboteur(source); }
        public string CleaningPrompt(Movement player)
        {
            if (!Portion.Present) return Kind == MessKind.Backflow && !Rinsed && Map.MapRules.Current.Network
                ? "先用水桶冲洗，再用拖把清理" : "按住清洁";
            string owner = Portion.Author.Equals(StoolOutput.AuthorOf(player)) ? "自己" : "他人";
            if (Map.MapRules.Current.Prison) return Dry ? $"{owner} · 已干透 · 劳务时刮" : $"{owner} · 按住 F 拖掉一半";
            return Dry ? $"{owner} · 已干透 · 需要刮铲" : $"{owner} · 干燥 {Dryness:P0} · 按住清洁";
        }

        public bool CanClean(Movement player)
        {
            if (!Portion.Present && Map.MapRules.Current.Network && Kind == MessKind.Backflow && !Rinsed) return false;
            if (player == null || player.GaitFalling) return false;
            var tool = Item.FindInSlot(player, player.ActiveHand);
            if (Map.MapRules.Current.Prison) { if (!Map.Prison.Current || !Map.Prison.Current.MayClean(player, this)) return false; }
            else if (!PalaceItem.IsScraper(tool) && (Dry || !Mop.IsMop(tool))) return false;
            var delta = Vector3.ProjectOnPlane(transform.position - player.transform.position, Vector3.up);
            return Mathf.Abs(transform.position.y - player.transform.position.y) < 1.6f && delta.magnitude <= NeedsRules.InteractionDistance && (delta.magnitude < .15f || Vector3.Dot(player.transform.forward, delta.normalized) >= NeedsRules.CleaningFacingCosine);
        }
    }
}
