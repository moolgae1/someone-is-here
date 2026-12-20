using System;
using System.Collections.Generic;

namespace HouseParty
{
    public enum Guest { Jamie, Dylan, Jess, Noah, Max }
    public enum PongPlayer { Jamie, Dylan, Jess, Noah, Max, Me }
    public enum EndingId { None, E1, E2, E3, E4 }
    // One bit per row of the fork sheet, in sheet order.
    [Flags]
    public enum ForkId
    {
        None = 0, F01 = 1, F02 = 2, F03 = 4, F04 = 8, F05 = 16,
        F10 = 32, F11 = 64, F12 = 128, F13 = 256, F14 = 512, F15 = 1024, F16 = 2048, F20 = 4096
    }
    public enum HoodieState { Sofa, Jamie, Noah, Cover }
    public enum BlanketState { Upstairs, Worn }
    // Worn → Table (beside the cup during his match) → Carried (soaked, on the way to the bar) → Drying.
    public enum HeadphoneState { Worn, Table, Carried, Drying }
    public enum BallState { Table, Falling, Rolling, UnderFridge, Carried, Placing }
    public enum Zone { Hall, Living, Kitchen, Upstairs, Outside }
    internal enum RetrievalStep { None, Pull, ToTable, Place }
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

        // Jamie: drinks only raise the gauge.
        public int Drunkenness { get; internal set; }
        public bool Stained { get; internal set; }
        public bool Wet { get; internal set; }
        public bool StrongPunch { get; internal set; }
        public bool BottleUsed { get; internal set; }
        public bool Asleep { get; internal set; }
        public bool OnSofa { get; internal set; }
        internal int CocktailIndex;
        internal int CocktailAt => CocktailIndex < Rules.CocktailTimes.Length ? Rules.CocktailTimes[CocktailIndex] : Midnight;

        // Max: every retrieved ball and every match he plays adds one.
        public int Heat { get; internal set; }
        public bool WindowOpen { get; internal set; }
        public bool NoahClosedWindow { get; internal set; }
        public bool MaxGuardsWindow => WindowOpen && Heat >= Rules.HeatWindow;
        internal int CoolAt;
        internal bool HeatSaid, Endured, ColdToast;

        // Noah: two points a minute for each draught, one when he wears the hoodie.
        public int ColdPoints { get; internal set; }
        public int Cold => HasBlanket ? 0 : Math.Min(Rules.ColdMax, ColdPoints / Rules.ColdStep);
        public int Draughts => (WindowOpen ? 1 : 0) + (Wind ? 1 : 0);
        internal int ColdSeen, ColdRetryAt, WindStage;
        internal bool Told, Heard;
        public HeadphoneState Headphones { get; internal set; }
        public bool CanHear => Headphones != HeadphoneState.Worn;

        // Jess: she turns the fan on after dancing and keeps it on while she is hot.
        public int JessHotUntil { get; internal set; }
        public bool JessGuardsFan => Wind && Now < JessHotUntil;
        internal bool Shush;

        // The TV faces the sofa. The ghost can only scramble it; the guests fix it or switch it off.
        public bool TvOn { get; internal set; } = true;
        public bool TvStatic => TvOn && Now < TvStaticUntil;
        internal int TvStaticUntil;
        internal bool TvOffPending;
        public bool CupSpilt { get; internal set; }

        public HoodieState Hoodie { get; internal set; }
        public BlanketState Blanket { get; internal set; }
        public bool HasBlanket => Blanket != BlanketState.Upstairs;
        // Guests who received what they wanted from Dylan do not climb again this night.
        internal readonly HashSet<Guest> Served = new();
        internal readonly List<Guest> Errands = new();
        public bool Received(Guest guest) => Served.Contains(guest);

        public int FastSongsLeft { get; internal set; } = Rules.FastSongLimit;
        public bool PhoneUsed { get; internal set; }
        public bool PhonePresent => !PhoneUsed;
        internal RetrievalStep Retrieval { get; set; }
        public int JessRetryAt { get; internal set; }
        public int PhotoAt { get; internal set; }
        public int ListenUntil { get; internal set; }
        public bool Listening => Now < ListenUntil;
        internal bool Wind, SpeakerOff, Record, Toasted, Danced, HeardMusic, Searched;
        internal bool Visited, Announced, PhoneHelped, Rolled, HeatHint, Watered;
        internal int FastUntil, BuzzUntil, ToastUntil;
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
        public string Schedule => (Ball == BallState.Table ? "" : "공 회수 중, ") +
            (RoundAt >= Midnight ? "경기 종료" :
            $"{TimeOf(RoundAt)}  {NameOf(Order[NextPlayer])} / {NameOf(Order[NextPlayer + 1])}");
        public static string NameOf(PongPlayer player) => player == PongPlayer.Me ? "나" :
            PartyActions.Data.Actors[(int)player].Name;
    }
}
