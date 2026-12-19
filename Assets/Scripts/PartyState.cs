using System;
using System.Collections.Generic;

namespace HouseParty
{
    public enum Guest { Jamie, Dylan, Jess, Noah, Max }
    public enum HoodieOwner { Sofa, Jamie, Noah }
    public enum Signal
    {
        ColdWind, FastSong, Toast, PongCall, Photo, PhoneBuzz, SpeakerOff,
        NeonOn, RecordPlaying, BallDropped, BoardChanged, StairEntry
    }

    // Four ticks per party second give 60 movement updates/s at the default speed. Pulses are valid on [start, end), once per listener.
    public sealed class PartyState
    {
        public const int Second = 4, Minute = 60 * Second;
        public const int Start = 21 * 60 * Minute;
        public const int PhotoTime = 23 * 60 * Minute;
        public const int Persistent = -1;
        public static readonly IReadOnlyDictionary<Signal, int> LifetimeMinutes =
            new Dictionary<Signal, int>
            {
                [Signal.ColdWind] = Persistent, [Signal.FastSong] = 3, [Signal.Toast] = 1,
                [Signal.PongCall] = 3, [Signal.Photo] = 3, [Signal.PhoneBuzz] = 2,
                [Signal.SpeakerOff] = Persistent, [Signal.NeonOn] = Persistent,
                [Signal.RecordPlaying] = Persistent, [Signal.BallDropped] = Persistent,
                [Signal.BoardChanged] = 1, [Signal.StairEntry] = 0
            };

        readonly int[] expires = new int[Enum.GetValues(typeof(Signal)).Length];
        readonly int[] heard = new int[Enum.GetValues(typeof(Signal)).Length];
        public int Now { get; internal set; } = Start;
        public string Clock => $"{Now / (60 * Minute):00}:{Now / Minute % 60:00}:{Now / Second % 60:00}";
        public bool Active(Signal s) => Now < expires[(int)s];
        public bool Available(Signal s, Guest who) =>
            Active(s) && (heard[(int)s] & (1 << (int)who)) == 0;
        internal void Consume(Signal s, Guest who) => heard[(int)s] |= 1 << (int)who;
        internal void Raise(Signal s)
        {
            int minutes = LifetimeMinutes[s];
            expires[(int)s] = minutes == Persistent ? int.MaxValue : Now + minutes * Minute;
            heard[(int)s] = 0;
        }

        internal void Set(Signal s, bool on)
        {
            if (on == Active(s)) return;
            if (on) Raise(s);
            else
            {
                expires[(int)s] = 0;
                if (s == Signal.ColdWind) WarmSince = Now;
            }
        }

        public int Drunkenness { get; internal set; }
        public bool Wet { get; internal set; }
        public bool StrongPunch { get; set; }
        public bool PhonePresent { get; internal set; } = true;
        public bool Round { get; internal set; }
        public bool Ended { get; internal set; }
        public HoodieOwner Hoodie { get; internal set; }
        internal bool HoodieReserved;
        internal bool FreeHoodie => Hoodie == HoodieOwner.Sofa && !HoodieReserved;
        internal bool Spill, Greeted, HintGiven, NearStairs;
        internal int WarmSince = Start, RetryAt, PhotoAt, AlibiAt, ShiverAt;
        internal int CocktailAt = Start + 60 * Minute;
        public int RoundAt { get; internal set; } = Start + 10 * Minute;
        public Guest Called { get; internal set; }
        internal Guest[] Order = { Guest.Jamie, Guest.Dylan, Guest.Jess, Guest.Noah };
        internal Guest[] PendingOrder, CheckedOrder;
        internal int NextPlayer;
    }
}
