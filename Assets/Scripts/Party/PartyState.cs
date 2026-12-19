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
        F06 = 32, F07 = 64, F08 = 128, F09 = 256, F10 = 512,
        F11 = 1024, F12 = 2048, F13 = 4096, F14 = 8192, F15 = 16384, F16 = 32768, F17 = 65536
    }
    public enum HoodieState { Sofa, Jamie, Noah, Held, Hanger, Cover }
    public enum BlanketState { Upstairs, Worn, Folded }
    public enum BallState { Table, Falling, Rolling, UnderFridge, Carried, Placing }
    public enum Signal
    {
        ColdWind, FastSong, Toast, PongCall, Photo, PhoneBuzz, SpeakerOff,
        NeonOn, RecordPlaying, BallDropped, UpstairsMusic
    }

    public sealed class PartyState
    {
        // Absolute game minutes. All intervals include the start and exclude the end.
        public static PartyRules Rules => PartyActions.Data.Rules;
        public static int Start => Rules.Start;
        public static int PhotoTime => Rules.PhotoTime;
        public static int Midnight => Rules.Midnight;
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
        internal int CocktailIndex;
        internal int CocktailAt => CocktailIndex < Rules.CocktailTimes.Length ? Rules.CocktailTimes[CocktailIndex] : Midnight;
        public int FastSongsLeft { get; internal set; } = Rules.FastSongLimit;
        public bool PhoneUsed { get; internal set; }
        public bool PhonePresent => !PhoneUsed;
        public bool WindowOpen { get; internal set; }
        public bool OnSofa { get; internal set; }
        public bool SpareHanger { get; internal set; }
        public bool HangerInUse { get; internal set; }
        public HoodieState Hoodie { get; internal set; }
        public BlanketState Blanket { get; internal set; }
        public bool HasBlanket => Blanket != BlanketState.Upstairs;
        public int JessRetryAt { get; internal set; }
        public int PhotoAt { get; internal set; }
        public int ListenUntil { get; internal set; }
        public bool Listening => Now < ListenUntil;
        public int ColdMinutes { get; internal set; }
        internal bool Wind, SpeakerOff, Record, Toasted, Danced, HeardMusic, Searched;
        internal bool Visited, Announced, Reminded, Shivered, PhoneHelped, MistookWind, ReceivedUpstairs, Rolled, HeatHint, CheckWindow;
        internal int WarmSince = Start, FastUntil, BuzzUntil, ToastUntil;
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
            Signal.BallDropped => Ball is BallState.Rolling or BallState.UnderFridge,
            Signal.UpstairsMusic => Record && SpeakerOff,
            _ => false
        };

        public BallState Ball { get; internal set; }
        public int RoundAt { get; internal set; } = Rules.FirstRound;
        public bool Round { get; internal set; }
        public PongPlayer First { get; internal set; }
        public PongPlayer SecondPlayer { get; internal set; }
        internal readonly HashSet<PongPlayer> Players = new();
        public bool InMatch(PongPlayer player) => Round && Players.Contains(player);
        public bool Practice => Round && (First == PongPlayer.Me || SecondPlayer == PongPlayer.Me);
        internal readonly PongPlayer[] Order = (PongPlayer[])Rules.Order.Clone();
        public IReadOnlyList<PongPlayer> Board => Order;
        public int NextPlayer { get; internal set; }
        public string Schedule => (Ball == BallState.Table ? "" : "공 회수 중 · ") +
            (RoundAt >= Midnight ? "경기 종료" :
            $"{TimeOf(RoundAt)}  {NameOf(Order[NextPlayer])} / {NameOf(Order[NextPlayer + 1])}");
        public static string NameOf(PongPlayer player) => player == PongPlayer.Me ? "나" :
            PartyActions.Data.Actors[(int)player].Name;
    }
}
