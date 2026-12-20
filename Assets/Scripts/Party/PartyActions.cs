using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HouseParty
{
    public enum Place
    {
        Here, Hall, Kitchen, Pong, Neon, Hoodie, Sofa, Stairs, Closet, Rest, Guard, Phone,
        Outside, Hallway, DJ, Switch, Bedroom, TableSide, Board, Waiting, PhotoEdge,
        Fridge, FrontDoor, Nightstand, SofaSide, Hanger, Window, UpstairsLanding, TableEdge, SpareHanger,
        Fan, Cup, Tv, Bar
    }

    [Serializable]
    public sealed class PartyAction
    {
        public string Id, Actor, Title, Parent, Category, Condition, Location, Destination;
        public string Timing, DurationText, LinkText, NextId, Line, AlternateLine, DialogueText, SpriteId;
        public string[] Clips, Parents;
        public int Preference, Minutes, OtherMinutes;
        public bool Enabled;
        public bool Idle => Category == "선호";
        [NonSerialized] public Place Place;
        [NonSerialized] public Guest Owner;
    }

    [Serializable]
    public sealed class PartyRules
    {
        public int Start, Midnight, PhotoTime, FirstRound, RoundInterval;
        public int[] CocktailTimes;
        public string[] Board, StairsFreeDuring, ClosetGuards;
        public string ClosetGuard;
        [NonSerialized] public PongPlayer[] Order;
        public int FastSongLimit, FastSongMinutes, BuzzMinutes, BounceDelay;
        public int PhotoCooldown, SearchCooldown;
        public int SpillAt, SleepAt, WarningAt, StrongDrink, KitchenAfter, BoardAt, AnnounceAt, LastHintAt;
        // Heat (Max), cold (Noah) and the two draught keepers.
        public int HeatWindow, HeatToast, HeatMax, CoolMinutes, JessHotMinutes;
        public int ColdStep, ColdMax, ColdRetry, HintAfter, TvStaticMinutes;
    }

    [Serializable]
    public sealed class PartyActor
    {
        public string Id, Name, Role, SpriteId, MatchAction;
    }

    [Serializable]
    public sealed class PartyObject
    {
        public string Id, Title, Location, Command, Condition, Effect, Stimulus, Response, Undo, Limit;
        public string Anchor, TargetAnchor, GhostClip;
        // Card shown when the ghost touches the object. Edit these in Observation.json.
        // Button is empty for things the ghost cannot move; Disabled is the grey button's text.
        public string Info, Button, AltButton, Disabled;
        public int Floor;
        public string[] ActionIds;
    }

    [Serializable]
    public sealed class PartyFork
    {
        public string Id, Title, Condition, Result, Severity, Signal, Recovery;
    }

    [Serializable]
    public sealed class PartyEnding
    {
        public string Id, Actor, Name, Reason, Condition, Opportunity, RouteText, Recovery, Discovery;
        public string Approach, Upstairs, Open, Blocked;
        public string[] Hints;
        [NonSerialized] public Guest Finder;
        [NonSerialized] public EndingId Ending;
    }

    [Serializable]
    public sealed class PartyTables
    {
        public int Version;
        public PartyRules Rules;
        public PartyActor[] Actors;
        public PartyAction[] Actions;
        public PartyObject[] Objects;
        public PartyFork[] Forks;
        public PartyEnding[] Endings;
        // Lines that drift above the TV, and what it shows while scrambled.
        public string[] Broadcast, BroadcastStatic;
        Dictionary<string, PartyAction> byId;
        Dictionary<Guest, PartyEnding> routes;
        Dictionary<int, PartyObject> objects;

        // Object IDs are stable and may have gaps (O14 and O16 were retired).
        public PartyObject ObjectFor(int number) => objects.TryGetValue(number, out var row) ? row : null;
        public PartyAction Get(string id) => byId.TryGetValue(id, out var row) ? row :
            throw new InvalidDataException($"행동 ID를 찾을 수 없습니다. {id}");
        public PartyEnding Route(Guest guest) => routes.TryGetValue(guest, out var route) ? route : null;

        static void Check(bool valid, string key)
        {
            if (!valid) throw new InvalidDataException($"Observation.json 항목 오류 — {key}");
        }

        public static PartyTables Parse(string json)
        {
            var data = JsonUtility.FromJson<PartyTables>(json);
            Check(data != null && data.Version == 3 && data.Rules != null, "Version / Rules");
            data.Validate();
            return data;
        }

        void Validate()
        {
            byId = new();
            routes = new();
            objects = new();
            Check(Actors?.Length == 6 && Actions?.Length > 0 && Objects?.Length > 0 &&
                  Forks?.Length == 13 && Endings?.Length == 4, "Actors / Actions / Objects / Forks / Endings");
            for (int i = 0; i < Actors.Length; i++)
                Check(Actors[i].Id == ((PongPlayer)i).ToString() && !string.IsNullOrEmpty(Actors[i].SpriteId), $"Actors[{i}]");
            var r = Rules;
            Check(r.Start < r.PhotoTime && r.PhotoTime < r.Midnight && r.RoundInterval > 0 &&
                  r.FirstRound >= r.Start && r.CocktailTimes?.Length > 0 && r.Board?.Length == Actors.Length &&
                  r.FastSongMinutes > 0 && r.BuzzMinutes > 0 && r.BounceDelay > 0 &&
                  r.SleepAt > r.WarningAt && r.WarningAt > r.SpillAt, "Rules");
            Check(r.HeatWindow > 0 && r.HeatToast > r.HeatWindow && r.HeatMax > r.HeatToast && r.CoolMinutes > 0 &&
                  r.JessHotMinutes > 0 && r.ColdStep > 0 && r.ColdMax == 3 && r.ColdRetry > 0, "Rules / Heat, Cold");
            for (int i = 0; i < r.CocktailTimes.Length; i++)
                Check(r.CocktailTimes[i] >= r.Start && r.CocktailTimes[i] < r.Midnight &&
                    (i == 0 || r.CocktailTimes[i-1] < r.CocktailTimes[i]), "CocktailTimes");
            r.Order = Array.ConvertAll(r.Board, Enum.Parse<PongPlayer>);
            Check(new HashSet<PongPlayer>(r.Order).SetEquals((PongPlayer[])Enum.GetValues(typeof(PongPlayer))), "Board");
            foreach (var a in Actions)
            {
                Check(!string.IsNullOrEmpty(a.Id) && byId.TryAdd(a.Id, a), $"Actions / {a.Id}");
                Check(Enum.TryParse(a.Actor, out a.Owner) && Enum.IsDefined(typeof(Guest), a.Owner) && a.Owner.ToString() == a.Actor &&
                      Enum.TryParse(a.Destination, out a.Place) && Enum.IsDefined(typeof(Place), a.Place) &&
                      a.SpriteId == Actors[(int)a.Owner].SpriteId && a.Clips?.Length > 0, $"{a.Id} / Actor, SpriteId, Clips, Destination");
                Check(a.Minutes >= 0 && a.OtherMinutes >= 0 && (a.Timing != "Fixed" || a.Minutes > 0), $"{a.Id} / Minutes");
                if (string.IsNullOrEmpty(a.Parent)) a.Parent = null; // RootId uses null for a root action.
            }
            foreach (var a in Actions)
            {
                Check(a.Parents != null && (a.Parents.Length == 0 ? a.Parent == null : a.Parent == a.Parents[0]), $"{a.Id} / Parent");
                foreach (string parent in a.Parents)
                    Check(Get(parent).Actor == a.Actor && parent != a.Id, $"{a.Id} / {parent}");
                if (!string.IsNullOrEmpty(a.NextId))
                    Check(Get(a.NextId).Actor == a.Actor && Get(a.NextId).Enabled && a.NextId != a.Id, $"{a.Id} / NextId");
            }
            for (int i = 0; i < Objects.Length; i++)
            {
                var o = Objects[i];
                Check(o.Id?.Length == 3 && o.Id[0] == 'O' && int.TryParse(o.Id.Substring(1), out int number) &&
                      objects.TryAdd(number, o) && o.Floor is >= 0 and <= 2 && o.ActionIds?.Length > 0 &&
                      !string.IsNullOrEmpty(o.Anchor) && !string.IsNullOrEmpty(o.GhostClip), $"Objects[{i}]");
                foreach (var id in o.ActionIds) Check(Get(id).Enabled, $"{o.Id} / {id}");
            }
            for (int i = 0; i < Forks.Length; i++)
                Check(Forks[i].Id == ((ForkId)(1 << i)).ToString(), $"Forks[{i}]");
            var endings = new HashSet<EndingId>();
            foreach (var e in Endings)
            {
                e.Finder = Enum.Parse<Guest>(e.Actor);
                e.Ending = Enum.Parse<EndingId>(e.Id);
                Check(e.Finder != Guest.Dylan && routes.TryAdd(e.Finder, e) && e.Hints?.Length == 3 &&
                      e.Ending != EndingId.None && endings.Add(e.Ending), $"Endings / {e.Id}");
                foreach (var id in new[] { e.Approach, e.Upstairs, e.Open, e.Blocked })
                    Check(Get(id).Enabled && Get(id).Owner == e.Finder, $"{e.Id} / {id}");
            }
            Check(Get("S31").Minutes >= Get("S31").OtherMinutes && Get("S31").OtherMinutes > 0 &&
                  Get("S62").OtherMinutes > 0 && Get("M21").OtherMinutes > 0 && Get("N41").OtherMinutes > 0 &&
                  Get("J51").OtherMinutes > 0 && Get("J70").Minutes > 0 && Get("D70").Minutes > 0 &&
                  Get("D21").Minutes > Get("J71").Minutes && Get("D50").Minutes > 0,
                  "S31 / S62 / M21 / N41 / J51 / J70 / D70 / D21 / D50");
            int round = Get("M01").Minutes;
            Check(round > 0 && Get("M02").Minutes + Get("M03").Minutes == round, "M01 / M02 / M03");
            foreach (string id in new[] { "S01", "S02", "N01", "N02", "J60", "J61" })
                Check(Get(id).Idle && Get(id).Minutes > 0, $"{id} / idle cycle");
            foreach (var actor in Actors)
            {
                // The ghost and Dylan never take a turn at the table.
                if (string.IsNullOrEmpty(actor.MatchAction)) continue;
                var match = Get(actor.MatchAction);
                Check(match.Actor == actor.Id && match.Enabled && match.Minutes == round, $"{actor.Id} / MatchAction");
            }
            Check(r.StairsFreeDuring != null && Array.IndexOf(r.StairsFreeDuring, r.ClosetGuard) >= 0, "ClosetGuard");
            Check(r.ClosetGuards?.Length > 0 && Array.TrueForAll(r.ClosetGuards,
                id => Array.IndexOf(r.StairsFreeDuring, id) >= 0), "ClosetGuards");
            foreach (var id in r.StairsFreeDuring)
                Check(Get(id).Owner == Guest.Dylan && Get(id).Enabled, $"StairsFreeDuring / {id}");
        }
    }

    public static class PartyActions
    {
        static PartyTables data;
        public static PartyTables Data => data ??= Load();
        public static PartyAction[] Rows => Data.Actions;
        public static PartyAction Get(string id) => Data.Get(id);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => data = null;

        public static PartyTables Load()
        {
            var file = Resources.Load<TextAsset>("Party/Observation");
            if (file == null) throw new FileNotFoundException("Resources/Party/Observation.json");
            return PartyTables.Parse(file.text);
        }
    }
}
