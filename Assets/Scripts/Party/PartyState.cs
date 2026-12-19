using System;
using System.Collections.Generic;

namespace HouseParty
{
    public enum Guest { Jamie, Dylan, Jess, Noah, Max }
    public enum PongPlayer { Jamie, Dylan, Jess, Noah, Max, Me }
    public enum EndingId { None, E1, E2, E3, E4 }
    [Flags]
    public enum ForkId
    {
        None = 0, F01 = 1, F02 = 2, F03 = 4, F04 = 8, F05 = 16,
        F06 = 32, F07 = 64, F08 = 128, F09 = 256, F10 = 512
    }
    public enum HoodieOwner { Sofa, Jamie, Noah }
    public enum BallState { Table, Bouncing, Lost }
    public enum Signal
    {
        ColdWind, FastSong, Toast, PongCall, Photo, PhoneBuzz, SpeakerOff,
        NeonOn, RecordPlaying, BallDropped, UpstairsMusic
    }

    public sealed class PartyState
    {
        // Absolute game minutes. All intervals include the start and exclude the end.
        public const int Start = 21 * 60, PhotoTime = 23 * 60, Midnight = 24 * 60;
        public int Now { get; internal set; } = Start;
        public static string TimeOf(int minute) => $"{minute / 60:00}:{minute % 60:00}";
        public string Clock => TimeOf(Now);
        public EndingId Ending { get; internal set; }
        public bool Ended => Ending != EndingId.None;
        public ForkId Forks { get; internal set; }
        public bool Asleep => (Forks & ForkId.F01) != 0;

        public int Drunkenness { get; internal set; }
        public bool Stained { get; internal set; }
        public bool Wet { get; internal set; }
        public bool StrongPunch { get; internal set; }
        public bool BottleUsed { get; internal set; }
        internal int CocktailAt = Start + 60;
        public int FastSongsLeft { get; internal set; } = 2;
        public bool PhoneUsed { get; internal set; }
        public bool PhonePresent => !PhoneUsed;
        public bool BackDoorOpen { get; internal set; }
        public HoodieOwner Hoodie { get; internal set; }
        public bool HasBlanket { get; internal set; }
        public int BlanketRetryAt { get; internal set; }
        public int JessRetryAt { get; internal set; }
        public int PhotoAt { get; internal set; }
        public int ListenUntil { get; internal set; }
        public bool Listening => Now < ListenUntil;
        public int ColdMinutes => Wind ? Now - ColdSince : 0;
        internal bool Wind, SpeakerOff, Record, Toasted, Danced, HeardMusic, Searched;
        internal bool Visited, Announced, Reminded, Shivered, PhoneHelped, Crossing;
        internal int ColdSince, WarmSince = Start, ComplainAt, FastUntil, BuzzUntil, ToastUntil;
        internal int NeonAt = -1, PhotoStart = -1, ShakeAt = -1, RoundEnd;
        internal readonly HashSet<Guest> Invited = new();
        internal readonly HashSet<Guest> Ready = new();
        public bool Active(Signal signal) => signal switch
        {
            Signal.ColdWind => Wind,
            Signal.FastSong => Now < FastUntil,
            Signal.Toast => Now < ToastUntil,
            Signal.PongCall => Round,
            Signal.Photo => PhotoStart >= 0,
            Signal.PhoneBuzz => Now < BuzzUntil,
            Signal.SpeakerOff => SpeakerOff,
            Signal.NeonOn => NeonAt >= 0,
            Signal.RecordPlaying => Record,
            Signal.BallDropped => Ball != BallState.Table,
            Signal.UpstairsMusic => Record && SpeakerOff,
            _ => false
        };

        public BallState Ball { get; internal set; }
        public int RoundAt { get; internal set; } = Start + 10;
        public bool Round { get; internal set; }
        public PongPlayer First { get; internal set; }
        public PongPlayer SecondPlayer { get; internal set; }
        internal readonly HashSet<PongPlayer> Players = new();
        public bool InMatch(PongPlayer player) => Round && Players.Contains(player);
        public bool Practice => Round && (First == PongPlayer.Me || SecondPlayer == PongPlayer.Me);
        internal readonly PongPlayer[] Order = { PongPlayer.Jamie, PongPlayer.Noah,
            PongPlayer.Max, PongPlayer.Dylan, PongPlayer.Me, PongPlayer.Jess };
        public IReadOnlyList<PongPlayer> Board => Order;
        public int NextPlayer { get; internal set; }
        public string Schedule => Ball == BallState.Lost ? "공 분실 · 경기 중단" :
            RoundAt >= Midnight ? "경기 종료" :
            $"{TimeOf(RoundAt)}  {NameOf(Order[NextPlayer])} / {NameOf(Order[NextPlayer + 1])}";
        public static string NameOf(PongPlayer player) => player switch
        {
            PongPlayer.Jamie => "제이미", PongPlayer.Dylan => "딜런", PongPlayer.Jess => "제스",
            PongPlayer.Noah => "노아", PongPlayer.Max => "맥스", _ => "나"
        };
    }
}
