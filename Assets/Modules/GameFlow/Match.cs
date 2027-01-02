using NatureCalls.Core;
using NatureCalls.Player;
using NatureCalls.Network;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NatureCalls.Map
{
    public enum MatchMode : byte { None, Offline, Networked }

    public static class Match
    {
        public static bool Frozen => MatchContext.Phase == MatchPhase.Ended || (MapRules.Current.Prison ? Prison.Current != null && Prison.Current.Ended : MapRules.Current.Palace && PalaceRound.Current?.Ended == true);

        private static readonly IRoundRules prison = new PrisonRules();
        private static readonly IRoundRules versus = new VersusRules();
        private static readonly IRoundRules palace = new PalaceRules();
        private static IRoundRules Rules => MapRules.Current.Round switch
        {
            RoundMode.Palace => palace,
            RoundMode.Prison => prison,
            RoundMode.Versus => versus,
            _ => null
        };

        internal static double BeginRound(double now, float reveal, float cleanup)
        {
            var rules = Rules;
            if (rules == null) return -1;
            rules.Begin();
            return now + rules.Duration(reveal, cleanup);
        }

        internal static MatchWinner Evaluate(double elapsed, float tidiness, bool expired, ref MatchPhase phase)
        {
            var rules = Rules;
            return rules == null ? MatchWinner.None : rules.Evaluate(elapsed, tidiness, expired, ref phase);
        }

        public const string DressingRoomScenePath = "Assets/Scenes/DressingRoom.unity";
        public static MatchMode Mode { get; private set; }
        public static int MapIndex { get; private set; } = -1;
        public static string ReturnMessage { get; private set; } = "";
        public static float RoundSeconds { get; private set; } = MatchRules.DefaultLengthSeconds;
        public const string RoundOverMessage = "收尾完成，按个人面积结算。";
        private static double phaseStart = -1;
        private static double offlineRoundEnd = -1;
        private static double settlementUntil = -1;
        private static double nextRandomEvent = -1;
        public static float SettlementDurationSeconds { get; set; } = MatchRules.SettlementSeconds;
        public static float CleanupDurationSeconds { get; set; } = MatchRules.CleanupSeconds;
        public static float RevealDurationSeconds { get; set; } = MatchRules.RevealSeconds;
        public static float RoundSecondsOverrideForTests { set { RoundSeconds = Mathf.Max(0.01f, value); if (phaseStart >= 0) offlineRoundEnd = phaseStart + RevealDurationSeconds + RoundSeconds + CleanupDurationSeconds; } }
        public static void BeginOfflineInCurrentSceneForTests() => BeginOfflineInCurrentScene();
        public static double OfflineRemaining => Mode != MatchMode.Offline ? -1 : Map.MapRules.Current.Palace ? PalaceRound.Current.Remaining : offlineRoundEnd >= 0 ? RoundClock.Remaining(offlineRoundEnd, Time.timeAsDouble) : -1;
        public static bool IsPlaying => MatchContext.Phase == MatchPhase.Playing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => End();

        internal static int? OfflineColor { get; private set; }

        public static void Begin(MatchMode mode, MapCatalog catalog, int mapIndex, int? offlineColor = null)
        {
            Prepare(mode, mapIndex, catalog[mapIndex].RoundSeconds);
            OfflineColor = mode == MatchMode.Offline ? offlineColor : null;
            string path = catalog[mapIndex].ScenePath;
            if (UI.RoomLoading.Current != null)
                UI.RoomLoading.Current.Load(path);
            else SceneManager.LoadScene(path, LoadSceneMode.Single);
        }
        internal static void BeginOfflineInCurrentScene() { if (Mode == MatchMode.None) Prepare(MatchMode.Offline, -1, MapRules.Current.Prison ? MapRules.Current.PrisonSettings.Duration : Map.MapRules.Current.Palace ? PalaceRound.Duration : MatchRules.DefaultLengthSeconds); }
        private static void Prepare(MatchMode mode, int mapIndex, float roundSeconds)
        {
            Mode = mode; MapIndex = mapIndex; RoundSeconds = Mathf.Max(1f, roundSeconds); offlineRoundEnd = -1; phaseStart = -1; settlementUntil = -1; nextRandomEvent = -1; ReturnMessage = "";
            MatchContext.Reset(); MatchContext.Schedule = MatchRules.Schedule(RoundSeconds);
            RoleRegistry.Clear(); MatchStats.Reset(); MatchDirector.Reset();
        }
        public static void StartOfflineRound()
        {
            if (Mode == MatchMode.None && MapRules.Current.Palace) { Rules.Begin(); return; }
            if (Mode != MatchMode.Offline || phaseStart >= 0) return;
            offlineRoundEnd = BeginRound(Time.timeAsDouble, RevealDurationSeconds, CleanupDurationSeconds);
            if (!MapRules.Current.Versus) return;
            phaseStart = Time.timeAsDouble; nextRandomEvent = phaseStart + UnityEngine.Random.Range(MatchRules.RandomEventMinSeconds, MatchRules.RandomEventMaxSeconds);
            MatchContext.Phase = MatchPhase.Reveal; MatchContext.Elapsed = 0; MatchContext.Tidiness = 100;
        }
        internal static void Tick(float seconds) => Rules?.Advance(seconds);

        public static void TickOfflineRound()
        {
            if (!MapRules.Current.Versus) return;
            if (Mode != MatchMode.Offline || phaseStart < 0) return;
            var now = Time.timeAsDouble;
            if (MatchContext.Phase == MatchPhase.Ended) { if (settlementUntil >= 0 && now >= settlementUntil) ReturnToDressingRoom(MatchContext.EndReason); return; } var since = now - phaseStart;
            var phase = MatchContext.Phase;
            var winner = Evaluate(since - RevealDurationSeconds, MatchContext.Tidiness, now >= offlineRoundEnd, ref phase);
            MatchContext.Phase = phase;
            MatchContext.Elapsed = System.Math.Max(0, since - RevealDurationSeconds);
            MatchContext.BlackoutRemaining = MatchDirector.BlackoutRemaining;
            if (MatchContext.Phase == MatchPhase.Playing && nextRandomEvent > 0 && Map.MapRules.Current.RandomEvents && now >= nextRandomEvent) { MatchDirector.TriggerNextEvent(); nextRandomEvent = now + UnityEngine.Random.Range(MatchRules.RandomEventMinSeconds, MatchRules.RandomEventMaxSeconds); }
            if (winner != MatchWinner.None)
                Finish(winner, MatchContext.Tidiness <= 0 ? "干净值归零，按个人面积结算。" : RoundOverMessage, true);
        }
        public static void SetTidiness(float value) => MatchContext.Tidiness = Mathf.Clamp(value, 0, 100);
        public static void Finish(MatchWinner winner, string message, bool cleanup)
        {
            MatchContext.Phase = MatchPhase.Ended; MatchContext.Winner = winner; MatchContext.EndReason = message ?? ""; MatchContext.Settlement = MatchStats.Snapshot(winner, message); settlementUntil = Time.timeAsDouble + Mathf.Max(0, SettlementDurationSeconds);
        }
        public static void ReturnToDressingRoom(string message = "") { End(); ReturnMessage = message ?? ""; SceneManager.LoadScene(DressingRoomScenePath, LoadSceneMode.Single); }
        public static string FailureMessage(string who, bool urgency) => "";
        public static string TakeReturnMessage() { var message = ReturnMessage; ReturnMessage = ""; return message; }
        public static void End() { OfflineColor = null; Mode = MatchMode.None; MapIndex = -1; offlineRoundEnd = -1; phaseStart = -1; settlementUntil = -1; nextRandomEvent = -1; MatchContext.Reset(); RoleRegistry.Clear(); MatchDirector.Reset(); SettlementDurationSeconds = MatchRules.SettlementSeconds; CleanupDurationSeconds = MatchRules.CleanupSeconds; RevealDurationSeconds = MatchRules.RevealSeconds; }
    }
}
