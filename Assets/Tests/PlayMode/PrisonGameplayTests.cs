#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NatureCalls.Tests
{
    public sealed class PrisonGameplayTests
    {
        const string PathName = "Assets/Scenes/Prison.unity";
        Playground world;
        Prison map;
        Movement player;
        Prison.Prisoner me;
        [UnitySetUp] public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PathName,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            map = Prison.Current;
            world = map.GetComponent<Playground>();
            player = world.OfflinePlayer;
            player.GetComponent<Input.PlayerInput>().enabled = false;
            player.GetComponent<PlayerAppearance>().SetBodyType(PlayerBodyType.Balanced);
            me = map.Find(player);
            Assert.IsTrue(map.Day.Running);
            Assert.AreEqual(2,Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None).Length);
            Assert.IsTrue(map.Rules.PlayerPush);
        }
        [UnityTearDown] public IEnumerator Unload()
        {
            Match.End();
            SceneManager.CreateScene("Prison gameplay cleanup");
            var scene = SceneManager.GetSceneByPath(PathName);
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            else if (SceneManager.GetSceneByPath(Match.DressingRoomScenePath).isLoaded)
                yield return SceneManager.UnloadSceneAsync(Match.DressingRoomScenePath);
        }
        void Place(float x,float z,Vector3 direction)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(x,.025f,z),Quaternion.LookRotation(direction));
            controller.enabled = true;
            Physics.SyncTransforms();
        }
        InteractionContext Context(Movement who = null) => new(who ? who : player, 0, false, null, false, (who ? who : player).ActiveHand);
        void Rank(Rank rank)
        {
            me.Inmate.Rank = rank;
            me.Inmate.Cell = rank == Core.Rank.Condemned ? PrisonDay.DeathCell : 0;
        }
        /// <summary>A second inmate who only stands where a test puts them.</summary>
        Prison.Prisoner Peer(float x, float z, Rank rank)
        {
            var peer = Object.Instantiate(world.PlayerPrefab,new Vector3(x,.025f,z),Quaternion.identity).GetComponent<Movement>();
            peer.GetComponent<Input.PlayerInput>().enabled = false;
            peer.SetControl(true);
            map.Register(peer,1);
            var inmate = map.Day.Inmates[1];
            inmate.Present = true;
            inmate.Rank = rank;
            inmate.Cell = rank == Core.Rank.Condemned ? PrisonDay.DeathCell : 1;
            Physics.SyncTransforms();
            return map.At(1);
        }
        void Until(Segment kind)
        {
            for (int i = 0; i < 400 && map.Day.Now.Kind != kind; i++) map.Advance(1);
            Assert.AreEqual(kind,map.Day.Now.Kind);
        }
        // Offline avatars all share client 0, so somebody else's deposits need an author of their own.
        Author Me => StoolOutput.AuthorOf(player);
        static readonly Author Other = new(7);
        Mess Drop(Author owner, float x, float z, int amount = 40, bool dry = false)
        {
            world.AddPortion(MessKind.Dropping,new Vector3(x,.025f,z),-1,null,new Portion(owner,StoolKind.Soft,amount));
            var mess = world.Messes.Last(m => m && m.Portion.Present);
            if (dry) world.ChangeMess(mess.Index,mess.Portion,Mess.Now - Portion.DrySeconds - 1);
            return world.Messes.First(m => m && m.Portion.Present && Mathf.Abs(m.transform.position.x-x)+Mathf.Abs(m.transform.position.z-z) < .1f);
        }
        float Area(Author owner) => world.Messes.Where(m => m && m.Portion.Present && m.Portion.Author.Equals(owner)).Sum(m => (float)m.Portion.Area);
        static bool Sit(Toilet pit, Movement who)
        {
            who.LookAt(pit.TargetCenter);
            who.SetPitch(70);
            return pit.Sit(who);
        }
        static Portion Load(Author owner) => new(owner,StoolKind.Soft,30);

        [UnityTest] public IEnumerator EveryScreenUsesTheSharedPieces()
        {
            yield return Shot("roll-call");
            var hud = Object.FindFirstObjectByType<UI.PrisonHud>();
            foreach (var name in new[] { "Clock", "Journal", "Live map", "Controls", "Round result" }) Assert.IsNotNull(hud.transform.Find(name),name);
            StringAssert.StartsWith("你是终身监禁",hud.Title);
            StringAssert.Contains("黄线",hud.Said);
            Until(Segment.Relief);
            me.Inmate.LockedUntil = me.Inmate.GateAt = 0;
            Place(0,9,Vector3.forward);
            yield return new WaitForSeconds(.6f);
            yield return Shot("relief");
            StringAssert.Contains("放茅",hud.News);
            StringAssert.Contains("坑",hud.Said);
            Peer(-.3f,4,Core.Rank.Detained);
            Drop(Me,0,6,60,true);
            Drop(Other,.2f,8,50);
            Until(Segment.Labor);
            Place(0,3.6f,Vector3.forward);
            player.SetPitch(20);
            yield return new WaitForSeconds(.6f);
            yield return Shot("labor");
            StringAssert.Contains("刮",hud.Said);
            Rank(Core.Rank.Condemned);
            Place(2.2f,9.5f,Vector3.right);
            yield return Shot("condemned");
        }

        [UnityTest] public IEnumerator AloneAnyRankCanBePractisedAndTheTunnelDug()
        {
            Assert.IsTrue(map.Practising);
            map.Practise(Core.Rank.Condemned);
            Assert.IsTrue(map.InCell(PrisonDay.DeathCell,player.transform.position));
            Place(3.4f,9.51f,Vector3.right);
            yield return new WaitForSeconds(4);
            yield return Shot("practice");
            StringAssert.StartsWith("你是死刑犯",Object.FindFirstObjectByType<UI.PrisonHud>().Title);
            var dig = Object.FindFirstObjectByType<PrisonDig>();
            Assert.IsTrue(dig.CanInteract(Context()));
            for (int i = 0; i < 10; i++) map.Dig(me.Slot);
            Assert.IsTrue(map.Day.TunnelOpen);
            map.Advance(map.Day.CheckIn > 0 ? map.Day.CheckIn + .1f : 0);
            Until(Segment.Labor);
            map.Advance(47.5f);
            Assert.IsFalse(map.Day.TunnelOpen,"Found at the next check");
            Assert.IsTrue(dig.CanInteract(Context()) || map.Day.MayDig(me.Slot),"With nobody to name, digging starts over");
            Peer(0,5,Core.Rank.Lifer);
            Assert.IsFalse(map.Practising);
            map.Practise(Core.Rank.Detained);
            Assert.AreEqual(Core.Rank.Condemned,me.Rank);
        }

        [Test] public void AbsenteesAreEscortedHomeAndLockedIn()
        {
            Place(0,7,Vector3.forward);
            map.Advance(19.6f);
            Assert.IsTrue(map.InCell(me.Inmate.Cell,player.transform.position));
            Assert.IsTrue(map.Day.Locked(me.Slot));
        }

        [Test] public void StandingOnTheLinePassesTheCall()
        {
            var line = map.Line(me.Inmate.Cell).position;
            Place(line.x,line.z,Vector3.forward);
            map.Advance(19.6f);
            Assert.IsFalse(map.Day.Locked(me.Slot));
        }

        [UnityTest] public IEnumerator LaborShutsTheLatrineToAllButTheDetained()
        {
            Until(Segment.Labor);
            bool Through()
            {
                Place(0,11,Vector3.forward);
                var driver = new GaitDriver();
                for (int i = 0; i < 200; i++) driver.Move(player,Vector3.forward);
                return player.transform.position.z > 12.6f;
            }
            yield return null;
            Assert.IsFalse(Through(),"Lifer");
            Rank(Core.Rank.Detained);
            yield return null;
            Assert.IsTrue(Through(),"Detained");
        }

        [UnityTest] public IEnumerator TheTunnelIsDugInStrokesAndLeadsToTheLatrine()
        {
            Rank(Core.Rank.Condemned);
            Place(3.4f,9.51f,Vector3.right);
            var dig = Object.FindFirstObjectByType<PrisonDig>();
            Assert.IsTrue(dig.CanInteract(Context()));
            for (int i = 0; i < 10; i++)
            {
                Assert.IsTrue(dig.Perform(Context()),"stroke "+i);
                Assert.IsFalse(dig.Perform(Context()),"Strokes cannot be hurried");
                yield return new WaitForSeconds(1.65f);
            }
            Assert.IsTrue(map.Day.TunnelOpen);
            yield return null;
            player.SetCrouching(true);
            var driver = new GaitDriver();
            foreach (var stop in new[] { new Vector3(4.68f,0,9.51f), new Vector3(4.68f,0,15.62f), new Vector3(-.5f,0,15.62f), new Vector3(-.5f,0,13.6f) })
                for (int i = 0; ; i++)
                {
                    var way = Vector3.ProjectOnPlane(stop-player.transform.position,Vector3.up);
                    if (way.magnitude < .06f) break;
                    Assert.Less(i,1500,$"Blocked at {player.transform.position} on the way to {stop}");
                    driver.Move(player,way.normalized);
                }
            Assert.IsTrue(map.InLatrine(player.transform.position));
        }

        [UnityTest] public IEnumerator FlushingReturnsAllButTheTopDepositAndTheFourthBursts()
        {
            var pit = map.Pits[0];
            pit.AddBowlStool(Load(Other));
            pit.AddBowlStool(Load(Me));
            Assert.IsTrue(pit.Flush(.1f));
            yield return null;
            Assert.Zero(Area(Me));
            Assert.Greater(Area(Other),0);
            Assert.IsTrue(pit.Flush(.1f),"No waiting between two flushes");
            float before = Area(Other);
            for (int i = 0; i < 3; i++) pit.AddBowlStool(Load(Me));
            Assert.Zero(Area(Me));
            pit.AddBowlStool(Load(Other));
            yield return null;
            Assert.Greater(Area(Me),0);
            Assert.Greater(Area(Other),before);
            Assert.IsTrue(pit.Blocked);
            Assert.Zero(pit.BowlStools);
        }

        [UnityTest] public IEnumerator TheRopeChangesPlacesWithWhoeverHasNotFinished()
        {
            Rank(Core.Rank.Condemned);
            var peer = Peer(.5f,13.55f,Core.Rank.Detained);
            Place(2.1f,11.45f,Vector3.forward);
            Assert.IsTrue(Sit(map.Pits[1],peer.Player));
            yield return null;
            Assert.IsTrue(Object.FindFirstObjectByType<PrisonRope>().Perform(Context()));
            Assert.AreEqual(Core.Rank.Detained,me.Rank);
            Assert.AreEqual(Core.Rank.Condemned,peer.Rank);
            Assert.IsTrue(map.Pits[1].Blocked);
            Assert.IsFalse(map.Pits[1].IsOccupied);
            yield return new WaitForSeconds(.3f);
            Assert.IsTrue(map.InCell(PrisonDay.DeathCell,peer.Player.transform.position),"The new Condemned is taken to the death cell");
            Assert.IsFalse(map.InCell(PrisonDay.DeathCell,player.transform.position),"Nobody stays behind the wrong locked door");
        }

        [UnityTest] public IEnumerator OnlyAFullerLiferSqueezes()
        {
            Until(Segment.Relief);
            var peer = Peer(-1.5f,13.55f,Core.Rank.Condemned);
            var pit = map.Pits[0];
            Assert.IsTrue(Sit(pit,peer.Player));
            Place(-1.5f,13.3f,Vector3.forward);
            player.LookAt(pit.TargetCenter);
            player.SetPitch(70);
            var squeeze = pit.GetComponent<PrisonSqueeze>();
            yield return null;
            Transit.Ready(player);
            Assert.IsTrue(squeeze.CanInteract(Context()));
            Rank(Core.Rank.Detained);
            Assert.IsFalse(squeeze.CanInteract(Context()));
            Rank(Core.Rank.Lifer);
            Assert.IsTrue(squeeze.Perform(Context()));
            Assert.AreSame(player,pit.Occupant);
        }

        [Test] public void TheBucketTakesWhatFallsInAndOnlyTheCondemnedCarriesIt()
        {
            var at = map.Pot.transform.position;
            for (int i = 0; i < 2; i++) Assert.IsTrue(map.Caught(player,at,Load(Me)));
            Assert.Zero(Area(Me));
            Place(at.x,at.z-.1f,Vector3.forward);
            Assert.IsFalse(map.Pot.CanPickupForHand(player));
            Rank(Core.Rank.Condemned);
            Assert.IsTrue(map.Pot.CanPickupForHand(player));
            map.Pot.Take(player);
            Assert.AreEqual(2,map.Pot.Count);
            Place(0,5,Vector3.forward);
            Assert.IsTrue(map.Pot.Perform(Context()));
            Assert.Zero(map.Pot.Count);
            Assert.AreEqual(2,world.Messes.Count(m => m && m.Portion.Present));
            Rank(Core.Rank.Detained);
            map.Advance(.02f);
            Assert.IsNull(map.Pot.PickedUpBy,"Whoever is no longer Condemned puts it down");
            at = map.Pot.transform.position;
            for (int i = 0; i < 4; i++) map.Caught(player,at,Load(Me));
            Assert.Zero(map.Pot.Count);
            Assert.AreEqual(6,world.Messes.Count(m => m && m.Portion.Present),"The fourth blows it up");
        }

        [Test] public void MoppingLeavesHalfAndPaysOldDebtsButNeverTheDetaineds()
        {
            Peer(0,9,Core.Rank.Condemned);
            var theirs = Drop(Other,0,5);
            var mine = Drop(Me,0,6.5f);
            Drop(Me,-.4f,2,40,true);
            Place(0,5,Vector3.forward);
            Assert.IsFalse(theirs.CanClean(player),"Wet deposits need the mop");
            map.Mop.Take(player);
            Assert.IsTrue(theirs.CanClean(player));
            Assert.IsFalse(mine.CanClean(player));
            float before = Area(Other), debt = Area(Me);
            Assert.IsTrue(world.Clean(theirs.Index,player));
            Assert.AreEqual(before/2,Area(Other),.05f);
            Assert.AreEqual(debt-before/4,Area(Me),.06f);
            Rank(Core.Rank.Detained);
            debt = Area(Me);
            var again = Drop(Other,.2f,5.2f);
            Assert.IsTrue(world.Clean(again.Index,player));
            Assert.AreEqual(debt,Area(Me),.001f);
            Assert.IsTrue(me.Inmate.Mopped);
        }

        [Test] public void LaborIsScrapedByHandOnce()
        {
            var own = Drop(Me,0,5,40,true);
            Drop(Me,0,6,40,true);
            Place(0,5,Vector3.forward);
            Assert.IsFalse(own.CanClean(player),"Only during labor");
            Until(Segment.Labor);
            Place(0,5,Vector3.forward);
            float before = Area(Me);
            Assert.IsTrue(world.Clean(own.Index,player));
            Assert.AreEqual(before*.75f,Area(Me),.05f);
            Assert.AreEqual(1,me.Inmate.Served);
            Assert.IsFalse(own.CanClean(player));
        }

        [Test] public void TheDetainedTakesTheMopOutOfOtherHands()
        {
            var peer = Peer(0,5.8f,Core.Rank.Lifer).Player;
            map.Mop.Take(peer);
            Place(0,5,Vector3.forward);
            var seize = Object.FindFirstObjectByType<PrisonSeize>();
            Assert.IsFalse(seize.CanInteract(Context()));
            Rank(Core.Rank.Detained);
            var parts = new System.Collections.Generic.List<Renderer>();
            NatureCalls.UI.TargetOutline.Collect(seize, parts);
            Assert.IsNotEmpty(parts);
            Assert.IsTrue(parts.All(r => r.transform.IsChildOf(peer.transform)));
            Assert.IsTrue(seize.Perform(Context()));
            Assert.AreSame(player,map.Mop.PickedUpBy);
        }

        [Test] public void EachRankCrossesWetPoopInItsOwnWay()
        {
            Peer(0,9,Core.Rank.Condemned);
            var mess = Drop(Other,0,5);
            Assert.IsFalse(map.Stops(player,mess));
            Assert.IsTrue(map.Drags(player,mess));
            Place(0,5,Vector3.forward);
            map.Advance(.02f);
            Assert.AreEqual(1,world.Messes.Count(m => m && m.Portion.Trace == Trace.Footprint));
            map.Advance(.02f);
            Assert.AreEqual(1,world.Messes.Count(m => m && m.Portion.Trace == Trace.Footprint),"One crossing, one set of prints");
            Rank(Core.Rank.Detained);
            Assert.IsTrue(map.Stops(player,mess));
            Rank(Core.Rank.Condemned);
            Assert.IsFalse(map.Stops(player,mess) || map.Drags(player,mess));
        }

        [Test] public void TheWhistleClearsWhoeverSitsWithoutAResult()
        {
            Until(Segment.Relief);
            var pit = map.Pits[0];
            Place(-1.5f,13.5f,Vector3.forward);
            Assert.IsTrue(Sit(pit,player));
            map.Advance(14);
            Assert.AreSame(player,pit.Occupant);
            map.Advance(1.1f);
            Assert.IsNull(pit.Occupant);
            Assert.IsFalse(Sit(pit,player));
        }

        [Test] public void ReleasingUnderTheSearchlightMeansTheCell()
        {
            Until(Segment.Relief);
            var lit = new Vector3(0,.025f,map.BeamZ);
            Place(lit.x,lit.z,Vector3.forward);
            Assert.IsFalse(map.Caught(player,lit,Load(Me)));
            Assert.IsTrue(map.Day.Locked(me.Slot));
            Assert.IsTrue(map.InCell(me.Inmate.Cell,player.transform.position));
        }

        [UnityTest] public IEnumerator LightsOutDropsWhatIsReadyInBedAndRanks()
        {
            Transit.Ready(player);
            map.Advance(map.Config.Duration+1);
            Assert.IsTrue(map.Ended);
            Assert.IsTrue(Match.Frozen);
            Assert.Greater(Area(Me),0);
            yield return Shot("result");
            Assert.IsTrue(Object.FindFirstObjectByType<UI.PrisonHud>().ResultVisible);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Collision(bool enabled)
        {
            var old = map.Rules;
            var rules = Object.Instantiate(old);
            map.Rules = rules;
            rules.PlayerPush = enabled;
            try
            {
                Place(0,5,Vector3.forward);
                var target = Peer(0,5.65f,Core.Rank.Condemned);
                var gait = target.Player.GetComponent<Gait>();
                gait.State.Impact(95);
                map.Push(me,target,Vector3.forward);
                Assert.AreEqual(enabled,gait.Falling);
                Assert.AreEqual(enabled,target.Player.transform.position.z>5.65f);
            }
            finally { map.Rules = old; Object.Destroy(rules); }
        }

        [UnityTest] public IEnumerator PrisonKeepsBodySignalsWithoutVersusCards()
        {
            yield return null;
            Assert.IsNotNull(Object.FindFirstObjectByType<UI.PrisonHud>());
            var shared = Object.FindFirstObjectByType<UI.VersusHud>();
            Assert.IsNotNull(shared);
            Assert.IsTrue(shared.GetComponent<Canvas>().enabled);
            Assert.IsNotNull(shared.transform.Find("Body"));
            Assert.IsNotNull(shared.transform.Find("Endurance pulse"));
            foreach (var name in new[] { "Tidiness", "Role", "Reveal", "End" })
                Assert.IsNull(shared.transform.Find(name), name);
        }

        [UnityTest] public IEnumerator SegmentsAndPainUseDifferentSignals()
        {
            var original = UI.VersusHudFeed.Transit;
            try
            {
                UI.VersusHudFeed.Transit = _ => new BowelState(0xfff0000ffff0ff00UL, 66, 6, false);
                yield return Shot("bowel");
                var gauge = Object.FindFirstObjectByType<UI.IntestineGauge>();
                Assert.Greater(gauge.rectTransform.rect.width, 150);
                var pain = gauge.transform.parent.Find("Pain");
                Assert.IsFalse(pain.gameObject.activeSelf);
                UI.VersusHudFeed.Transit = _ => new BowelState(ulong.MaxValue, 130, 0, true);
                yield return Shot("pain");
                Assert.IsTrue(pain.gameObject.activeSelf);
                Assert.AreEqual(1f,gauge.Fill);
            }
            finally { UI.VersusHudFeed.Transit = original; }
        }

        [UnityTest] public IEnumerator HoldQReturnsToDressingRoom()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            try
            {
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState(Key.Q));
                keyboard.MakeCurrent();
                Assert.IsTrue(Input.InputReader.ExitHeld);
                var deadline = Time.realtimeSinceStartup + 6;
                while (!SceneManager.GetSceneByPath(Match.DressingRoomScenePath).isLoaded &&
                    Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(SceneManager.GetSceneByPath(Match.DressingRoomScenePath).isLoaded);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest] public IEnumerator SeatRoutes()
        {
            var failures = new System.Collections.Generic.List<string>();
            var input = player.GetComponent<Input.PlayerInput>();

            foreach (var toilet in Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None))
            {
                var front = toilet.SittingRotation * Vector3.forward;
                var start = toilet.TargetCenter + front * .86f;
                Place(start.x,start.z,-front);
                player.LookAt(toilet.TargetCenter);
                player.SetPitch(70);
                yield return new WaitForSeconds(.55f);
                bool entered = input.TryToilet();
                string id = toilet.transform.parent.name + "/" + toilet.name;
                if (!entered) { failures.Add(id+" entry"); continue; }
                float until = Time.time + .85f;
                do
                {
                    yield return null;
                    Assert.Zero(world.Camera.Output.cullingMask & (1 << NatureCalls.Camera.CameraController.LocalBodyLayer),id);
                } while (Time.time < until);
                var pose = player.GetComponent<FurniturePose>();
                var paper = toilet.GetComponentInChildren<PaperRoll>();
                if (pose.Toilet != toilet || !toilet.Contains(player)) failures.Add(id+" occupant");
                if (!paper.CanPickup(player)) failures.Add(id+" paper");
                if (!toilet.Stand(player)) { failures.Add(id+" exit"); break; }
                yield return new WaitForSeconds(.75f);
                Assert.IsTrue(player.GetComponent<CharacterController>().enabled);
                Assert.IsFalse(pose.Active);
            }
            Assert.IsEmpty(failures,string.Join(", ",failures));
        }

        [UnityTest] public IEnumerator Controls()
        {
            var exit = Object.FindObjectsByType<UI.MatchExit>(FindObjectsSortMode.None).Single();
            exit.Hold(true,.5f);
            Assert.AreEqual(.5f,exit.HoldProgress);
            exit.Hold(false,0);
            Assert.AreEqual(0,exit.HoldProgress);
            Assert.AreEqual(1f,map.Config.WalkSpeedScale);
            var pit = map.Pits[1];
            var input = player.GetComponent<Input.PlayerInput>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            IEnumerator PressKey(Key key = Key.C)
            {
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState(key));
                keyboard.MakeCurrent();
                yield return null;
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState());
                yield return null;
            }
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            void Mouse(Vector2 delta, bool left, bool right)
            {
                InputSystem.Update();
                var state = new MouseState { delta = delta };
                if (left) state = state.WithButton(MouseButton.Left);
                if (right) state = state.WithButton(MouseButton.Right);
                InputState.Change(mouse, state);
                mouse.MakeCurrent();
            }
            try
            {
                input.CaptureMouse = false;
                input.enabled = true;
                yield return null;
                yield return PressKey(Key.Space);
                Assert.IsTrue(player.Airborne, "Space jumps in prison");
                yield return new WaitForSeconds(1f);
                Assert.IsFalse(player.Airborne);
                Mouse(Vector2.zero,true,false); yield return null;
                Assert.IsFalse(input.TryGetHand(true,out _,out _,out _),"left");
                Mouse(Vector2.zero,false,false); yield return null;
                Mouse(Vector2.zero,false,true); yield return null;
                Assert.IsFalse(input.TryGetHand(false,out _,out _,out _),"right");
                Mouse(Vector2.zero,false,false); yield return null;
                Place(pit.TargetCenter.x,pit.TargetCenter.z-.9f,Vector3.forward);
                player.LookAt(pit.TargetCenter);
                yield return null;
                yield return new WaitForSeconds(.55f);
                yield return Shot("approach");
                yield return PressKey();
                Assert.AreSame(player,pit.Occupant,"sit");
                yield return new WaitForSeconds(.9f);
                Transit.Ready(player);
                var pose = player.GetComponent<FurniturePose>();
                var paper = pit.GetComponentInChildren<PaperRoll>();
                yield return Shot("sitting");
                yield return PressKey();
                Assert.IsTrue(input.IsToileting);
                yield return Shot("release");
                float until = Time.time + 9;
                while (input.IsToileting && Time.time < until) yield return null;
                var needs = player.GetComponent<PlayerNeeds>();
                yield return Shot("after");
                Assert.IsTrue(input.Unwiped);
                Assert.AreEqual(1,pit.BowlStools);
                yield return PressKey(Key.E);
                Assert.AreSame(paper,input.HeldItem);
                int uses = paper.RemainingUses;
                int required = needs.PaperRequired;
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState(Key.F));
                yield return new WaitForSeconds(4);
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState());
                yield return null;
                yield return PressKey(Key.E);
                yield return new WaitForSeconds(.9f);
                yield return Shot("stood");
                Assert.IsFalse(input.Unwiped);
                Assert.AreEqual(uses-required,paper.RemainingUses);
                Assert.IsFalse(pose.Active);
                Assert.IsTrue(player.GetComponent<CharacterController>().enabled);
            }
            finally
            {
                input.enabled = false;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        IEnumerator Shot(string name)
        {
            yield return null;
            yield return null;
            const string dir = "Artifacts/PrisonPreview";
            Directory.CreateDirectory(dir);
            var camera = world.Camera.Output;
            Assert.IsNotNull(Object.FindFirstObjectByType<UI.PrisonHud>());
            // Overlay canvases are not part of a camera render; move every root HUD canvas onto the camera
            // so the shot shows what the player sees (prison HUD plus the shared body gauges).
            var moved = new System.Collections.Generic.List<Canvas>();
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                moved.Add(canvas);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + .05f + .001f * (200 - canvas.sortingOrder);
            }
            Canvas.ForceUpdateCanvases();
            var rt = RenderTexture.GetTemporary(1280,720,24);
            var previous = RenderTexture.active;
            var image = new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0,0,1280,720),0,0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(dir,"gameplay-"+name+".png"),image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(image);
                foreach (var canvas in moved) if (canvas) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
        }
    }
}
#endif
