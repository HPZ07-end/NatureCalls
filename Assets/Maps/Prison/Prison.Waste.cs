using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    // Toilets, the bucket, the mop and what each rank does about somebody else's poop.
    public sealed partial class Prison
    {
        // ---------- the two toilets ----------

        internal bool MaySit(Movement player) => Find(player) is not { } p || Time.time >= p.BannedUntil;

        /// <summary>Authority: something landed in a toilet, so its occupant has finished.</summary>
        internal void Deposited(Toilet toilet)
        {
            int pit = System.Array.IndexOf(Pits, toilet);
            if (pit < 0) return;
            done[pit] = true;
            if (Find(toilet.Occupant) is { } p) p.Sat = 0;
        }

        // Nobody camps on a toilet: the guard whistles after a while without a result, or a while after it.
        // Getting up for a moment does not restart the count.
        void WatchPit(int pit, float seconds)
        {
            var toilet = Pits[pit];
            foreach (var p in prisoners)
            {
                if (!p.Player || Pits.Any(t => t.Occupant == p.Player)) continue;
                p.OffSeat += seconds / Pits.Length;
                if (p.OffSeat > Config.WhistleBan) p.Sat = 0;
            }
            var sitter = Find(toilet.Occupant);
            if (sitter == null) { done[pit] = false; return; }
            sitter.OffSeat = 0;
            if (sitter.Player.GetComponent<PlayerNeeds>().Toileting) return;
            sitter.Sat += seconds;
            if (sitter.Sat < Config.Whistle) return;
            sitter.Sat = 0;
            sitter.BannedUntil = Time.time + Config.WhistleBan;
            Interrupt(sitter.Player);
            Say(Notice.Whistle, sitter.Slot);
        }

        /// <summary>A Lifer with an urge takes the seat from anybody emptier, except in the act.</summary>
        internal bool MaySqueeze(Movement player, Toilet toilet)
        {
            var p = Find(player);
            var sitter = Find(toilet.Occupant);
            if (p == null || sitter == null || p == sitter || p.Rank != Rank.Lifer || !Day.Running || !MaySit(player) || Item.FindCarriedBy(player)) return false;
            var mine = player.GetComponent<PlayerNeeds>();
            var theirs = sitter.Player.GetComponent<PlayerNeeds>();
            return mine.CanRelease && !theirs.Toileting && mine.Bowel > theirs.Bowel;
        }

        internal bool Squeeze(Movement player, Toilet toilet)
        {
            if (!authority || !MaySqueeze(player, toilet)) return false;
            var sitter = Find(toilet.Occupant);
            Interrupt(sitter.Player);
            sitter.BannedUntil = Time.time + 1.5f;
            toilet.Sit(player);
            if (toilet.Occupant == player) Archive.ArchiveTracker.Report(player, "squeeze");
            Say(Notice.Squeeze, Find(player).Slot, sitter.Slot);
            return true;
        }

        internal bool MayPull(Movement player) => Find(player) is { } p && Day.MayPull(p.Slot) &&
            InCell(PrisonDay.DeathCell, player.transform.position) && !Pits[1].Clogged;

        internal bool Pull(Movement player)
        {
            if (!authority || !MayPull(player)) return false;
            Archive.ArchiveTracker.Report(player, "rope");
            var toilet = Pits[1];
            var sitter = Find(toilet.Occupant);
            bool caught = sitter != null && !done[1];
            if (sitter != null) Interrupt(sitter.Player);
            toilet.Clog();
            int slot = Find(player).Slot;
            if (caught) Swapped(Day.Exchange(slot, sitter.Slot, SwapReason.Rope));
            else Say(Notice.Rope, slot);
            return true;
        }

        // ---------- the bucket ----------

        /// <summary>Authority: a release over the bucket goes in. Under the searchlight anything else gets its owner escorted.</summary>
        internal bool Caught(Movement player, Vector3 landing, Portion portion)
        {
            if (!authority) return false;
            if (!Pot.PickedUpBy && !Pot.Stored && Distance(landing, Pot.transform.position) <= Config.BucketRadius &&
                Mathf.Abs(landing.y - Pot.transform.position.y) < 1)
            {
                Pot.Portions.Add(portion);
                if (Pot.Portions.Count < Config.Burst) return true;
                Spill(Pot.Portions, Pot.transform.position, .45f);
                Say(Notice.BucketBurst);
                return true;
            }
            if (Find(player) is { } p && Lit(landing) && Day.Running)
            {
                Day.Escort(p.Slot);
                Escort(p.Slot, true);
            }
            return false;
        }

        void Spill(List<Portion> portions, Vector3 around, float radius)
        {
            for (int i = 0; i < portions.Count; i++)
            {
                float angle = i * 2.4f;
                var at = around + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (portions.Count > 1 ? radius : 0);
                at.y = .025f;
                world.AddPortion(portions[i].Kind == StoolKind.Loose ? MessKind.LooseStool : MessKind.Dropping, at, -1, null, portions[i]);
            }
            portions.Clear();
        }

        /// <summary>Into a toilet when the carrier stands at one, otherwise onto the floor in front.</summary>
        internal bool Dump(Movement player)
        {
            if (!authority || Pot.PickedUpBy != player || Pot.Portions.Count == 0 || Find(player)?.Rank != Rank.Condemned) return false;
            Archive.ArchiveTracker.Report(player, "ChamberPot");
            var toilet = Pits.FirstOrDefault(t => !t.IsOccupied && !t.Clogged && t.Contains(player));
            if (toilet)
            {
                toilet.PourIn(Pot.Portions);
                Pot.Portions.Clear();
                return true;
            }
            var ahead = player.transform.forward;
            float reach = .75f;
            if (Physics.Raycast(player.transform.position + Vector3.up * .5f, ahead, out var hit, 1.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                reach = Mathf.Max(.1f, hit.distance - .35f);
            Spill(Pot.Portions, player.transform.position + ahead * reach, .22f);
            return true;
        }

        void PutDown(Item item)
        {
            var at = item.PickedUpBy.transform.position + item.PickedUpBy.transform.forward * .1f;
            item.ApplySharedRest(new Vector3(at.x, .02f, at.z), Quaternion.identity);
            Network.Facilities.Current?.PublishItem(item);
        }

        // ---------- cleaning ----------

        internal bool MaySeize(Movement player) => Find(player) is { Rank: Rank.Detained } && Mop.PickedUpBy && Mop.PickedUpBy != player &&
            Vector3.Distance(player.transform.position, Mop.PickedUpBy.transform.position) < 1.5f && FreeHand(player).HasValue;

        static HandSide? FreeHand(Movement player)
        {
            if (!Item.FindInSlot(player, player.ActiveHand)) return player.ActiveHand;
            var other = player.ActiveHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            return Item.FindInSlot(player, other) ? null : other;
        }

        internal bool Seize(Movement player)
        {
            if (!authority || !MaySeize(player)) return false;
            int from = Find(Mop.PickedUpBy)?.Slot ?? 0;
            Mop.Take(player, FreeHand(player).Value);
            if (Mop.PickedUpBy == player) Archive.ArchiveTracker.Report(player, "seize");
            Say(Notice.Seize, Find(player).Slot, from);
            return true;
        }

        /// <summary>Wet deposits need the mop and are never one's own. Dry ones are the labor duty, with bare hands and a brush.</summary>
        internal bool MayClean(Movement player, Mess mess)
        {
            var p = Find(player);
            if (p == null || !Day.Running) return false;
            var tool = Item.FindInSlot(player, player.ActiveHand);
            if (!mess.Portion.Present) return Mop.IsMop(tool);
            var at = mess.transform.position;
            if (mess.Dry) return !tool && Day.MayScrape(p.Slot) && (Within(hall, at) || Within(laundry, at) || InCell(PrisonDay.DeathCell, at));
            return Mop.IsMop(tool) && Public(at) && !mess.Portion.Author.Equals(StoolOutput.AuthorOf(player));
        }

        /// <summary>Something dry is left for the labor duty.</summary>
        public bool AnythingDry => world.Messes.Any(m => m && m.Portion.Present && m.Dry &&
            (Within(hall, m.transform.position) || Within(laundry, m.transform.position) || InCell(PrisonDay.DeathCell, m.transform.position)));

        internal bool Clean(Mess mess, Movement player)
        {
            if (!authority || !MayClean(player, mess)) return false;
            var p = Find(player);
            var before = mess.Portion;
            bool dry = mess.Dry, own = before.Author.Equals(StoolOutput.AuthorOf(player));
            var after = PrisonWaste.Half(before, dry ? before.Trace : Trace.Scrubbed);
            int index = mess.Index;
            if (after.HasValue) world.ChangeMess(index, after.Value, dry ? mess.DroppedAt : Mess.Now - Portion.DrySeconds);
            else Remove(index);
            if (!dry) Day.Mopped(p.Slot);
            if (!own && p.Rank != Rank.Detained) PayDebts(player, PrisonWaste.Credit(before, after));
            Archive.ArchiveTracker.Report(player, "area", before.Area - (after?.Area ?? 0));
            if (!dry) Archive.ArchiveTracker.Report(player, "Mop");
            if (dry && Day.Serve(p.Slot))
            {
                Archive.ArchiveTracker.Report(player, "labor");
                Say(Notice.Served, p.Slot);
            }
            return true;
        }

        void PayDebts(Movement player, float credit)
        {
            var author = StoolOutput.AuthorOf(player);
            var debts = world.Messes.Where(m => m && m.Portion.Present && m.Dry && m.Portion.Author.Equals(author))
                .OrderByDescending(m => m.Portion.Area).ToArray();
            foreach (var debt in debts)
            {
                if (credit < .03f) return;
                int index = debt.Index;
                var rest = PrisonWaste.Pay(debt.Portion, ref credit);
                if (rest.HasValue) world.ChangeMess(index, rest.Value, debt.DroppedAt);
                else Remove(index);
            }
        }

        void Remove(int index)
        {
            if (Network.Facilities.Current is { IsSpawned: true } server) server.RemoveMess(index);
            else world.RemoveMess(index);
        }

        // ---------- walking over it ----------

        /// <summary>The Detained cannot, a Lifer wades, the Condemned does not care.</summary>
        internal bool Stops(Movement player, Mess mess) => Wall(mess) && Find(player)?.Rank == Rank.Detained;
        internal bool Drags(Movement player, Mess mess) => Wall(mess) && Find(player)?.Rank != Rank.Condemned;
        static bool Wall(Mess mess) => mess.Portion.Present && !mess.Dry && mess.Portion.Trace == Trace.None;

        void Tread(Prisoner p, Vector3 at)
        {
            var author = StoolOutput.AuthorOf(p.Player);
            bool on = p.Rank == Rank.Lifer && world.Messes.Any(m => m && Wall(m) && m.Excludes(author, at));
            if (on)
            {
                if (!p.Treading && Time.time > p.TreadUntil)
                    world.AddPortion(MessKind.Dropping, new Vector3(at.x, .025f, at.z), -1, p.Player,
                        new Portion(author, StoolKind.Soft, Config.Footprint, Trace.Footprint));
                p.TreadUntil = Time.time + 1;
            }
            p.Treading = on;
        }

        // ---------- the searchlight ----------

        /// <summary>Where the beam meets the corridor floor. Follows from the clock, so every peer agrees.</summary>
        public float BeamZ => 1.6f + 9.8f * Mathf.PingPong(Day.Elapsed / 12, 1);
        public bool Lit(Vector3 at) => Within(hall, at) && Mathf.Abs(at.z - BeamZ) < Config.BeamRadius;
    }
}
