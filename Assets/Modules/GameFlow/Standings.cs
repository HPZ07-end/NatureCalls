using System;
using System.Collections.Generic;
using System.Text;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Map
{
    public struct Standing : INetworkSerializeByMemcpy, IEquatable<Standing>
    {
        public Author Author;
        public int Slot;
        public int Tiles;
        public bool Equals(Standing other) => Author.Equals(other.Author) && Slot == other.Slot && Tiles == other.Tiles;
    }

    public static class Standings
    {
        public static List<Standing> Calculate(IEnumerable<Mess> messes, List<Standing> participants)
        {
            var coverage = new Dictionary<Author, Footprint>();
            foreach (var participant in participants) coverage[participant.Author] = new Footprint();
            foreach (var mess in messes)
            {
                if (!mess || !mess.Portion.Present || !coverage.TryGetValue(mess.Portion.Author, out var area)) continue;
                var at = mess.transform.position;
                area.Cover(at.x, at.y, at.z, mess.Portion);
            }
            for (int i = 0; i < participants.Count; i++)
            {
                var row = participants[i];
                row.Tiles = coverage[row.Author].Tiles;
                participants[i] = row;
            }
            return Sort(participants);
        }

        // Space counts each remaining share once, including floating and vertical deposits.
        // Use the existing integer ranking key, in display units instead of ground tiles.
        internal const double SpaceAreaUnit = .0001;
        internal static List<Standing> CalculateSpace(IEnumerable<SpaceWaste> waste, List<Standing> participants)
        {
            var totals = new Dictionary<Author, double>();
            foreach (var group in waste)
            {
                if (!group || group.IsUrine || !group.Portion.Present) continue;
                var author = group.Portion.Author;
                totals.TryGetValue(author, out double area);
                totals[author] = area + group.RemainingStoolArea;
            }
            for (int i = 0; i < participants.Count; i++)
            {
                var row = participants[i];
                totals.TryGetValue(row.Author, out double area);
                row.Tiles = (int)Math.Round(area / SpaceAreaUnit);
                participants[i] = row;
            }
            return Sort(participants);
        }

        private static List<Standing> Sort(List<Standing> participants)
        {
            participants.Sort((a, b) => a.Tiles == b.Tiles ? a.Slot.CompareTo(b.Slot) : a.Tiles.CompareTo(b.Tiles));
            return participants;
        }

        public static string Summary(bool showColors = false)
        {
            var room = LobbyRoom.Current;
            if (room != null && room.IsSpawned)
            {
                if (room.Results.Count == 0) return "等待服务器结算";
                double unit = MapRules.Current.Space ? SpaceAreaUnit : Footprint.TileArea;
                var text = new StringBuilder();
                int rank = 1;
                for (int i = 0; i < room.Results.Count; i++)
                {
                    var row = room.Results[i];
                    if (i > 0 && row.Tiles != room.Results[i - 1].Tiles) rank = i + 1;
                    if (i > 0) text.AppendLine();
                    string name = row.Author.Id == room.LocalClientId ? "你" : $"玩家 {row.Slot + 1}";
                    if (showColors)
                    {
                        var tint = Player.LobbyPalette.ForAuthor(row.Author);
                        name = $"<color=#{ColorUtility.ToHtmlStringRGB(Color.Lerp(tint, Color.white, .25f))}>{name}</color>";
                    }
                    text.Append($"{rank}  {name}   {row.Tiles * unit:0.0000} m²");
                }
                return text.ToString();
            }
            var world = MessSinkRegistry.Current as Playground;
            return world ? world.LocalResult : "";
        }
    }
}
